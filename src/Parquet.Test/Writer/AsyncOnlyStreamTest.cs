using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Parquet.Schema;
using Xunit;

namespace Parquet.Test.Writer;

/// <summary>
/// Writing asynchronously makes no synchronous calls on the output, and passes the caller's token to it. A stream that
/// refuses synchronous I/O, as ASP.NET Core's response body does by default, can be written to.
/// </summary>
public class AsyncOnlyStreamTest {

    [Fact]
    public async Task Writing_makes_no_synchronous_calls() {
        var schema = new ParquetSchema(new DataField<int>("id"), new DataField<string>("name"));
        var output = new AsyncOnlyStream();

        await using(ParquetWriter writer = await ParquetWriter.CreateAsync(schema, output)) {
            using ParquetRowGroupWriter rg = writer.CreateRowGroup();
            await rg.WriteAsync<int>(schema.DataFields[0], new[] { 1, 2, 3 });
            await rg.WriteAsync(schema.DataFields[1], new[] { "a", "b", null });
        }

        output.Data.Position = 0;
        await using ParquetReader reader = await ParquetReader.CreateAsync(output.Data);
        using ParquetRowGroupReader rgr = reader.OpenRowGroupReader(0);
        int[] ids = new int[3];
        await rgr.ReadAsync<int>(schema.DataFields[0], ids);
        Assert.Equal(new[] { 1, 2, 3 }, ids);
    }

    [Fact]
    public async Task Writing_a_column_passes_its_token_to_every_call() {
        var schema = new ParquetSchema(new DataField<int>("id"));
        var output = new AsyncOnlyStream();
        using var cts = new CancellationTokenSource();

        await using ParquetWriter writer = await ParquetWriter.CreateAsync(schema, output);
        using ParquetRowGroupWriter rg = writer.CreateRowGroup();
        output.Tokens.Clear();
        await rg.WriteAsync<int>(schema.DataFields[0], new[] { 1, 2, 3 }, cancellationToken: cts.Token);

        Assert.NotEmpty(output.Tokens);
        Assert.All(output.Tokens, t => Assert.Equal(cts.Token, t));
    }

    /// <summary>A forward-only output that throws on any synchronous write or flush, and records each call's token.</summary>
    sealed class AsyncOnlyStream : Stream {
        public MemoryStream Data { get; } = new();
        public List<CancellationToken> Tokens { get; } = new();

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => Data.Length;
        public override long Position { get => Data.Position; set => throw new NotSupportedException(); }

        public override void Flush() => throw new InvalidOperationException("Synchronous operations are disallowed.");
        public override void Write(byte[] buffer, int offset, int count) => Flush();
        public override void Write(ReadOnlySpan<byte> buffer) => Flush();
        public override void WriteByte(byte value) => Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) {
            Tokens.Add(cancellationToken);
            return Task.CompletedTask;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) {
            Tokens.Add(cancellationToken);
            Data.Write(buffer.Span);
            return default;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
