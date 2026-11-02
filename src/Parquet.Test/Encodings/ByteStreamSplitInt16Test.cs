using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Parquet.Meta;
using Parquet.Meta.Proto;
using Parquet.Schema;
using Xunit;

namespace Parquet.Test.Encodings;

/// <summary>
/// short and ushort are stored as INT32, so BYTE_STREAM_SPLIT gives them four streams, as int. Two streams (their
/// in-memory width) made files parquet-cpp rejects ("data size not aligned with type INT32").
/// data/parquet-cpp/byte_stream_split_int16.parquet was written by parquet-cpp (docs/changes/0026-*.md).
/// </summary>
public class ByteStreamSplitInt16Test : TestBase {

    static async Task<byte[]> WriteAsync<T>(T[] values) where T : struct {
        var field = new DataField<T>("v");
        var options = new ParquetOptions { CompressionMethod = CompressionMethod.None };
        options.ColumnEncodingHints["v"] = EncodingHint.ByteSplitStream;
        using var ms = new MemoryStream();
        await using(ParquetWriter writer = await ParquetWriter.CreateAsync(new ParquetSchema(field), ms, options)) {
            using ParquetRowGroupWriter rg = writer.CreateRowGroup();
            await rg.WriteAsync<T>(field, values);
        }
        return ms.ToArray();
    }

    /// <summary>The values of the only data page of a file's only (required) column.</summary>
    static async Task<byte[]> PageValuesAsync(byte[] file) {
        using var ms = new MemoryStream(file);
        long offset;
        await using(ParquetReader reader = await ParquetReader.CreateAsync(ms, leaveStreamOpen: true)) {
            offset = reader.Metadata!.RowGroups[0].Columns[0].MetaData!.DataPageOffset;
        }
        ms.Position = offset;
        PageHeader header = PageHeader.Read(new ThriftCompactProtocolReader(ms));
        Assert.Equal(Meta.Encoding.BYTE_STREAM_SPLIT, header.DataPageHeader!.Encoding);
        return file.AsSpan((int)ms.Position, header.CompressedPageSize).ToArray();
    }

    /// <summary>The spec's layout: four streams, stream j holding byte j of every value as a little-endian INT32.</summary>
    static byte[] Int32Streams(int[] values) {
        byte[] streams = new byte[values.Length * sizeof(int)];
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        for(int i = 0; i < values.Length; i++) {
            BinaryPrimitives.WriteInt32LittleEndian(bytes, values[i]);
            for(int j = 0; j < sizeof(int); j++) {
                streams[(j * values.Length) + i] = bytes[j];
            }
        }
        return streams;
    }

    static async Task<T[]> ReadAsync<T>(Stream file, string column, int count) where T : struct {
        await using ParquetReader reader = await ParquetReader.CreateAsync(file);
        using ParquetRowGroupReader rg = reader.OpenRowGroupReader(0);
        T[] values = new T[count];
        await rg.ReadRawAsync<T>(reader.Schema.GetDataFields().Single(f => f.Name == column), values, null, null);
        return values;
    }

    [Fact]
    public async Task Shorts_are_split_as_int32() {
        short[] values = { 1, -2, 300, short.MinValue, short.MaxValue };
        byte[] file = await WriteAsync(values);
        Assert.Equal(Int32Streams(values.Select(v => (int)v).ToArray()), await PageValuesAsync(file));
        Assert.Equal(values, await ReadAsync<short>(new MemoryStream(file), "v", values.Length));
    }

    [Fact]
    public async Task Ushorts_are_split_as_int32() {
        ushort[] values = { 1, 2, 65535, 32768, 0 };
        byte[] file = await WriteAsync(values);
        Assert.Equal(Int32Streams(values.Select(v => (int)v).ToArray()), await PageValuesAsync(file));
        Assert.Equal(values, await ReadAsync<ushort>(new MemoryStream(file), "v", values.Length));
    }

    [Fact]
    public async Task Shorts_from_parquet_cpp() {
        using Stream file = OpenTestFile("parquet-cpp/byte_stream_split_int16.parquet");
        Assert.Equal(new short[] { 1, -2, 300, short.MinValue, short.MaxValue }, await ReadAsync<short>(file, "s", 5));
    }

    [Fact]
    public async Task Ushorts_from_parquet_cpp() {
        using Stream file = OpenTestFile("parquet-cpp/byte_stream_split_int16.parquet");
        Assert.Equal(new ushort[] { 1, 2, 65535, 32768, 0 }, await ReadAsync<ushort>(file, "u", 5));
    }
}
