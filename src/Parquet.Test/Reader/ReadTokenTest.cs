using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Parquet.Encryption;
using Parquet.Schema;
using Xunit;
using Encoding = System.Text.Encoding;

namespace Parquet.Test.Reader;

/// <summary>Reading a file passes the caller's token to every asynchronous read of the input.</summary>
public class ReadTokenTest {

    const int Rows = 500;
    static readonly DataField<int> Id = new("id");
    static readonly DataField<long?> Big = new("big");
    static readonly byte[] FooterKey = Encoding.ASCII.GetBytes("0123456789012345");

    /// <summary>A stream over a copy of the bytes that records the token of every asynchronous read.</summary>
    sealed class TokenRecordingStream : MemoryStream {
        public TokenRecordingStream(byte[] data) {
            Write(data, 0, data.Length);
            Position = 0;
        }

        public List<CancellationToken> Tokens { get; } = new();

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) {
            Tokens.Add(cancellationToken);
            return base.ReadAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) {
            Tokens.Add(cancellationToken);
            return base.ReadAsync(buffer, cancellationToken);
        }
    }

    static async Task<byte[]> WriteAsync(CompressionMethod method, bool encrypted) {
        var options = new ParquetOptions {
            CompressionMethod = method, WritePageIndex = true, MaxDataPageValues = 100,
            Encryption = encrypted ? new ParquetEncryptionOptions { FooterKey = FooterKey } : null,
        };
        options.BloomFilters["id"] = 0.01;
        using var ms = new MemoryStream();
        await using(ParquetWriter writer = await ParquetWriter.CreateAsync(new ParquetSchema(Id, Big), ms, options)) {
            using ParquetRowGroupWriter rg = writer.CreateRowGroup();
            await rg.WriteAsync<int>(Id, Enumerable.Range(0, Rows).ToArray());
            await rg.WriteAsync<long>(Big, Enumerable.Range(0, Rows).Select(i => i % 7 == 0 ? null : (long?)i).ToArray());
        }
        return ms.ToArray();
    }

    [Theory]
    [InlineData(CompressionMethod.None, false)]
    [InlineData(CompressionMethod.Snappy, false)]
    [InlineData(CompressionMethod.Gzip, false)]
    [InlineData(CompressionMethod.Brotli, false)]
    [InlineData(CompressionMethod.Zstd, false)]
    [InlineData(CompressionMethod.LZ4, false)]
    [InlineData(CompressionMethod.Snappy, true)]
    public async Task Every_read_gets_the_token(CompressionMethod method, bool encrypted) {
        var input = new TokenRecordingStream(await WriteAsync(method, encrypted));
        using var cts = new CancellationTokenSource();
        CancellationToken token = cts.Token;
        ParquetOptions? options = encrypted ? new ParquetOptions { Decryption = new ParquetDecryptionOptions { FooterKey = FooterKey } } : null;

        await using(ParquetReader reader = await ParquetReader.CreateAsync(input, options, cancellationToken: token)) {
            using ParquetRowGroupReader rg = reader.OpenRowGroupReader(0);
            await rg.ReadAsync<int>(Id, new int[Rows], cancellationToken: token);
            await rg.ReadAsync<long>(Big, new long?[Rows], cancellationToken: token);
            Assert.NotNull(await rg.ReadColumnIndexAsync(Id, token));
            Assert.NotNull(await rg.ReadOffsetIndexAsync(Id, token));
            Assert.NotNull(await rg.ReadBloomFilterAsync(Id, token));
        }

        Assert.NotEmpty(input.Tokens);
        Assert.All(input.Tokens, t => Assert.Equal(token, t));
    }

    [Fact]
    public async Task Appending_reads_the_footer_with_the_token() {
        var output = new TokenRecordingStream(await WriteAsync(CompressionMethod.Snappy, false));
        using var cts = new CancellationTokenSource();
        CancellationToken token = cts.Token;

        await using(ParquetWriter writer = await ParquetWriter.CreateAsync(new ParquetSchema(Id, Big), output, append: true, cancellationToken: token)) {
            using ParquetRowGroupWriter rg = writer.CreateRowGroup();
            await rg.WriteAsync<int>(Id, new[] { 1 }, cancellationToken: token);
            await rg.WriteAsync<long>(Big, new long?[] { 1 }, cancellationToken: token);
        }

        Assert.NotEmpty(output.Tokens);
        Assert.All(output.Tokens, t => Assert.Equal(token, t));
    }
}
