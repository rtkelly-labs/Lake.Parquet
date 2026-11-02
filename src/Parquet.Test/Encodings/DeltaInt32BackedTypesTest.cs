using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Parquet.Meta;
using Parquet.Meta.Proto;
using Parquet.Schema;
using Xunit;

namespace Parquet.Test.Encodings;

/// <summary>
/// short, ushort and uint are stored as INT32, whose DELTA_BINARY_PACKED deltas are 32-bit two's complement. Deltas
/// computed in the values' own width (wrapping at 16 bits, or unsigned) decoded to different values in parquet-cpp:
/// [-32768, 32767, 0] read back as [-32768, -32769, -65536]. The pages written are decoded here as the spec defines
/// them; data/parquet-cpp/delta_binary_packed_*.parquet were written by parquet-cpp (docs/changes/0027-*.md).
/// </summary>
public class DeltaInt32BackedTypesTest : TestBase {

    static async Task<byte[]> WriteAsync<T>(T[] values) where T : struct {
        var field = new DataField<T>("v");
        var options = new ParquetOptions { CompressionMethod = CompressionMethod.None };
        options.ColumnEncodingHints["v"] = EncodingHint.DeltaBinaryPacked;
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
        Assert.Equal(Meta.Encoding.DELTA_BINARY_PACKED, header.DataPageHeader!.Encoding);
        return file.AsSpan((int)ms.Position, header.CompressedPageSize).ToArray();
    }

    /// <summary>
    /// DELTA_BINARY_PACKED INT32 values, decoded as the spec defines them: a header (block size, miniblocks per block,
    /// value count, zigzag first value), then blocks of a zigzag min delta, one bit width per miniblock and the
    /// miniblocks' bit-packed (little-endian) deltas less the min delta; arithmetic wraps at 32 bits. The first value
    /// and min deltas are zigzag varints of 32-bit integers, which parquet-cpp refuses to read past 32 bits.
    /// </summary>
    static int[] DecodeInt32(byte[] page) {
        int pos = 0;
        uint VarInt() {
            ulong v = 0;
            for(int shift = 0; ; shift += 7) {
                byte b = page[pos++];
                v |= (ulong)(b & 0x7F) << shift;
                if(b < 0x80) {
                    Assert.True(v <= uint.MaxValue, $"varint {v} is wider than 32 bits");
                    return (uint)v;
                }
            }
        }
        int ZigZag() {
            uint v = VarInt();
            return (int)(v >> 1) ^ -(int)(v & 1);
        }

        int blockSize = (int)VarInt();
        int miniblocks = (int)VarInt();
        int count = (int)VarInt();
        int perMiniblock = blockSize / miniblocks;
        var values = new List<int> { ZigZag() };
        while(values.Count < count) {
            int minDelta = ZigZag();
            byte[] widths = page.AsSpan(pos, miniblocks).ToArray();
            pos += miniblocks;
            for(int m = 0; m < miniblocks && values.Count < count; m++) {
                int start = pos * 8;
                for(int i = 0; i < perMiniblock; i++) {
                    uint packed = 0;
                    for(int bit = 0; bit < widths[m]; bit++) {
                        int at = start + (i * widths[m]) + bit;
                        packed |= (uint)((page[at / 8] >> (at % 8)) & 1) << bit;
                    }
                    if(values.Count < count)
                        values.Add(unchecked(values[^1] + minDelta + (int)packed));
                }
                pos += perMiniblock * widths[m] / 8;
            }
        }
        Assert.Equal(page.Length, pos);
        return values.ToArray();
    }

    static async Task<T[]> ReadAsync<T>(Stream file, string column, int count) where T : struct {
        await using ParquetReader reader = await ParquetReader.CreateAsync(file);
        using ParquetRowGroupReader rg = reader.OpenRowGroupReader(0);
        T[] values = new T[count];
        await rg.ReadRawAsync<T>(reader.Schema.GetDataFields().Single(f => f.Name == column), values, null, null);
        return values;
    }

    static readonly short[] Shorts = { short.MinValue, short.MaxValue, 0, -1, short.MinValue };
    static readonly ushort[] Ushorts = { 0, ushort.MaxValue, 1, 40000, 0 };
    // spans a delta larger than int.MaxValue, which must wrap in 32 bits
    static readonly uint[] Uints = Enumerable.Range(0, 300).Select(i => i % 3 == 0 ? uint.MaxValue - (uint)i : (uint)i * 7).ToArray();

    [Fact]
    public async Task Short_extremes() {
        byte[] file = await WriteAsync(Shorts);
        Assert.Equal(Shorts.Select(v => (int)v), DecodeInt32(await PageValuesAsync(file)));
        Assert.Equal(Shorts, await ReadAsync<short>(new MemoryStream(file), "v", Shorts.Length));
    }

    [Fact]
    public async Task Ushort_extremes() {
        byte[] file = await WriteAsync(Ushorts);
        Assert.Equal(Ushorts.Select(v => (int)v), DecodeInt32(await PageValuesAsync(file)));
        Assert.Equal(Ushorts, await ReadAsync<ushort>(new MemoryStream(file), "v", Ushorts.Length));
    }

    [Fact]
    public async Task Uints_keep_their_bits() {
        byte[] file = await WriteAsync(Uints);
        Assert.Equal(Uints.Select(v => unchecked((int)v)), DecodeInt32(await PageValuesAsync(file)));
        Assert.Equal(Uints, await ReadAsync<uint>(new MemoryStream(file), "v", Uints.Length));
    }

    [Fact]
    public async Task Shorts_and_ushorts_from_parquet_cpp() {
        using(Stream file = OpenTestFile("parquet-cpp/delta_binary_packed_int16.parquet"))
            Assert.Equal(Shorts, await ReadAsync<short>(file, "s", Shorts.Length));
        using(Stream file = OpenTestFile("parquet-cpp/delta_binary_packed_int16.parquet"))
            Assert.Equal(Ushorts, await ReadAsync<ushort>(file, "u", Ushorts.Length));
    }

    [Fact]
    public async Task Uints_from_parquet_cpp() {
        using Stream file = OpenTestFile("parquet-cpp/delta_binary_packed_uint32.parquet");
        Assert.Equal(Uints, await ReadAsync<uint>(file, "ui", Uints.Length));
    }
}
