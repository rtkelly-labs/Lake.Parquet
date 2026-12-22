using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Parquet.Encodings;
using Parquet.Meta;
using Parquet.Meta.Proto;
using Parquet.Schema;
using Xunit;

namespace Parquet.Test;

/// <summary>
/// Counts and lengths in pages checked against the data they index (docs/changes/0104-decoder-bounds-checks.md), for
/// corrupt pages the malformed-file corpus does not generate.
/// </summary>
public class DecoderBoundsTest {

    static readonly DataField<string> S = new("s");

    /// <summary>A dictionary-encoded string column of two entries, 8 bytes and 1 byte long, with nulls.</summary>
    static async Task<byte[]> WriteDictionaryColumnAsync() {
        var ms = new MemoryStream();
        var options = new ParquetOptions { ColumnEncodingHints = { ["s"] = EncodingHint.Dictionary } };
        await using(ParquetWriter w = await ParquetWriter.CreateAsync(new ParquetSchema(S), ms, options)) {
            using ParquetRowGroupWriter rg = w.CreateRowGroup();
            await rg.WriteAsync(S, Enumerable.Range(0, 100).Select(i => i % 5 == 0 ? null : i % 2 == 0 ? "aaaaaaaa" : "b").ToArray());
        }
        return ms.ToArray();
    }

    static async Task<ColumnMetaData> ColumnAsync(byte[] file) {
        await using ParquetReader reader = await ParquetReader.CreateAsync(new MemoryStream(file));
        return reader.Metadata!.RowGroups[0].Columns[0].MetaData!;
    }

    static async Task<string?[]> ReadAsync(byte[] file) {
        await using ParquetReader reader = await ParquetReader.CreateAsync(new MemoryStream(file));
        using ParquetRowGroupReader rg = reader.OpenRowGroupReader(0);
        string?[] values = new string?[rg.RowCount];
        await rg.ReadAsync(S, values);
        return values;
    }

    [Fact]
    public async Task The_unedited_file_reads() {
        string?[] values = await ReadAsync(await WriteDictionaryColumnAsync());
        Assert.Equal(Enumerable.Range(0, 100).Select(i => i % 5 == 0 ? null : i % 2 == 0 ? "aaaaaaaa" : "b"), values);
    }

    [Fact]
    public async Task Dictionary_encoded_page_without_a_dictionary_page_fails() {
        byte[] file = await WriteDictionaryColumnAsync();

        // the footer no longer points at the dictionary page, so reading starts at the data page
        int length = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(file.Length - 8));
        int start = file.Length - 8 - length;
        FileMetaData meta = FileMetaData.Read(new ThriftCompactProtocolReader(new MemoryStream(file, start, length)));
        Assert.NotNull(meta.RowGroups[0].Columns[0].MetaData!.DictionaryPageOffset);
        meta.RowGroups[0].Columns[0].MetaData!.DictionaryPageOffset = null;
        var footer = new MemoryStream();
        meta.Write(new ThriftCompactProtocolWriter(footer));
        byte[] edited = [.. file.AsSpan(0, start), .. footer.ToArray(), 0, 0, 0, 0, .. "PAR1"u8];
        BinaryPrimitives.WriteInt32LittleEndian(edited.AsSpan(edited.Length - 8), (int)footer.Length);

        await Assert.ThrowsAsync<ParquetException>(() => ReadAsync(edited));
    }

    [Theory]
    [InlineData(3)] // 3 values of at least 4 bytes fit in the page's 17 bytes, but only 2 are there
    [InlineData(5)] // 5 BYTE_ARRAY values need at least 20 bytes
    public async Task Dictionary_page_claiming_more_values_than_it_holds_fails(int claimed) {
        byte[] file = await WriteDictionaryColumnAsync();
        EditPageHeader(file, (await ColumnAsync(file)).DictionaryPageOffset!.Value, ph => {
            Assert.Equal(2, ph.DictionaryPageHeader!.NumValues);
            Assert.Equal(17, ph.UncompressedPageSize);
            ph.DictionaryPageHeader.NumValues = claimed;
        });

        await Assert.ThrowsAsync<ParquetException>(() => ReadAsync(file));
    }

    /// <summary>Rewrites a page header in place, and returns where the page's bytes start.</summary>
    static int EditPageHeader(byte[] file, long offset, Action<PageHeader> edit) {
        var ms = new MemoryStream(file) { Position = offset };
        PageHeader ph = PageHeader.Read(new ThriftCompactProtocolReader(ms));
        edit(ph);
        var header = new MemoryStream();
        ph.Write(new ThriftCompactProtocolWriter(header));
        Assert.Equal(ms.Position - offset, header.Length);
        header.ToArray().CopyTo(file, offset);
        return (int)ms.Position;
    }

    static readonly DataField<int?> I = new("i");

    /// <summary>
    /// Writes an uncompressed optional column of 0 to 99, edits its one page and reads it back. The definition levels
    /// say every value is there, so a value the page lacks used to stay as the (pooled) buffer held it.
    /// </summary>
    static async Task<int?[]> ReadEditedAsync(EncodingHint hint, Action<byte[], ColumnMetaData> edit) {
        var ms = new MemoryStream();
        var options = new ParquetOptions { CompressionMethod = CompressionMethod.None, ColumnEncodingHints = { ["i"] = hint } };
        await using(ParquetWriter w = await ParquetWriter.CreateAsync(new ParquetSchema(I), ms, options)) {
            using ParquetRowGroupWriter rg = w.CreateRowGroup();
            await rg.WriteAsync<int>(I, Enumerable.Range(0, 100).Select(i => (int?)i).ToArray());
        }
        byte[] file = ms.ToArray();
        edit(file, await ColumnAsync(file));
        await using ParquetReader reader = await ParquetReader.CreateAsync(new MemoryStream(file));
        using ParquetRowGroupReader r = reader.OpenRowGroupReader(0);
        int?[] values = new int?[100];
        await r.ReadAsync<int>(I, values);
        return values;
    }

    [Fact]
    public async Task Plain_page_shorter_than_its_values_fails() {
        Assert.Equal(Enumerable.Range(0, 100).Select(i => (int?)i), await ReadEditedAsync(EncodingHint.Default, (_, _) => { }));
        await Assert.ThrowsAsync<ParquetException>(() => ReadEditedAsync(EncodingHint.Default, (file, column) =>
            EditPageHeader(file, column.DataPageOffset, ph => {
                Assert.Equal(Encoding.PLAIN, ph.DataPageHeader!.Encoding);
                ph.CompressedPageSize -= 200;
                ph.UncompressedPageSize -= 200;
            })));
    }

    [Fact]
    public async Task Levels_for_fewer_values_than_the_page_has_fail() =>
        await Assert.ThrowsAsync<ParquetException>(() => ReadEditedAsync(EncodingHint.Default, (file, column) => {
            // 4 bytes of length, then one RLE run of 100 (header 200) that becomes one of 50
            int run = EditPageHeader(file, column.DataPageOffset, _ => { }) + 4;
            Assert.Equal([0xC8, 0x01, 0x01], file[run..(run + 3)]);
            file[run] = 0xE4;
            file[run + 1] = 0x00;
        }));

    [Fact]
    public async Task Decoding_fewer_values_than_the_page_has_fails() =>
        await Assert.ThrowsAsync<ParquetException>(() => ReadEditedAsync(EncodingHint.DeltaBinaryPacked, (file, column) => {
            // DELTA_BINARY_PACKED: blocks of 1024 in 32 miniblocks, 100 values, which become 50
            int header = file.AsSpan().IndexOf(new byte[] { 0x80, 0x08, 0x20, 0x64 });
            Assert.InRange(header, column.DataPageOffset, file.Length);
            file[header + 3] = 50;
        }));

    public static TheoryData<byte[]> ShortBitWidthLists => new() {
        // block of 128 values in 4 miniblocks, 2 values, first value 0; min delta 0 and one of the four bit widths
        new byte[] { 0x80, 0x01, 0x04, 0x02, 0x00, 0x00, 0x00 },
        // 200 values: a whole first block (min delta, four bit widths of 0), then a second block cut off in its bit widths
        new byte[] { 0x80, 0x01, 0x04, 0xC8, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 },
    };

    [Theory]
    [MemberData(nameof(ShortBitWidthLists))]
    public void Delta_lengths_cut_off_in_their_bit_widths_fail(byte[] page) {
        Assert.Throws<InvalidDataException>(() =>
            DeltaLengthByteArrayEncoder.Decode<ReadOnlyMemory<byte>>(page, new ReadOnlyMemory<byte>[200], 200));
        Assert.Throws<InvalidDataException>(() =>
            DeltaByteArrayEncoder.Decode<ReadOnlyMemory<byte>>(page, new ReadOnlyMemory<byte>[200], 200));
    }

    // A bit-packed run (header 3: one group of 8) whose bytes are missing used to decode nothing and return 0, so an
    // optional column's read could complete from its definition levels with indexes never written.
    [Fact]
    public void Bit_packed_run_missing_its_bytes_fails() =>
        Assert.Throws<InvalidDataException>(() => RleBitpackedHybridEncoder.Decode(new byte[] { 3 }, 1, new int[8], 8));

    [Fact]
    public void Bit_packed_run_with_its_bytes_decodes() {
        int[] dest = new int[8];
        Assert.Equal(8, RleBitpackedHybridEncoder.Decode(new byte[] { 3, 0b1010_1010 }, 1, dest, 8));
        Assert.Equal(new[] { 0, 1, 0, 1, 0, 1, 0, 1 }, dest);
    }

    // Bit width 0 has no value bytes at all: a dictionary of one entry, every index 0.
    [Fact]
    public void Bit_packed_run_of_width_zero_decodes_zeros() {
        int[] dest = Enumerable.Repeat(-1, 8).ToArray();
        Assert.Equal(8, RleBitpackedHybridEncoder.Decode(new byte[] { 3 }, 0, dest, 8));
        Assert.All(dest, v => Assert.Equal(0, v));
    }
}
