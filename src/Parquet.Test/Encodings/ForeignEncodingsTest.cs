using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Parquet.Test.Encodings;

/// <summary>
/// Files from other writers use DELTA_BINARY_PACKED, BYTE_STREAM_SPLIT and DELTA_BYTE_ARRAY for columns whose CLR
/// type is not their physical type (parquet-mr's v2 writer uses delta encoding for every INT32 and INT64 column).
/// Their decoders only produce physical values, so reading a timestamp, date, decimal, int8 or UUID column so
/// encoded threw NotSupportedException. data/parquet-cpp/logical_types_*.parquet were written by parquet-cpp, one
/// encoding per file (docs/changes/0028-*.md).
/// </summary>
public class ForeignEncodingsTest : TestBase {

    const string DeltaBinaryPacked = "logical_types_delta_binary_packed";
    const string ByteStreamSplit = "logical_types_byte_stream_split";
    const string DeltaByteArray = "logical_types_delta_byte_array";

    static readonly DateTime Epoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    async Task<T[]> ReadAsync<T>(string file, string column, int count) where T : struct {
        using Stream s = OpenTestFile($"parquet-cpp/{file}.parquet");
        await using ParquetReader reader = await ParquetReader.CreateAsync(s);
        using ParquetRowGroupReader rg = reader.OpenRowGroupReader(0);
        T[] values = new T[count];
        await rg.ReadRawAsync<T>(reader.Schema.GetDataFields().Single(f => f.Name == column), values, null, null);
        return values;
    }

    [Theory]
    [InlineData(DeltaBinaryPacked)]
    [InlineData(ByteStreamSplit)]
    public async Task Timestamps(string file) {
        long[] micros = { 0, 1_000_000, -5, 1_700_000_000_000_000 };
        Assert.Equal(micros.Select(m => Epoch.AddTicks(m * 10)), await ReadAsync<DateTime>(file, "ts", micros.Length));
    }

    [Theory]
    [InlineData(DeltaBinaryPacked)]
    [InlineData(ByteStreamSplit)]
    public async Task Dates(string file) {
        int[] days = { 0, 1, -1, 19_000 };
        Assert.Equal(days.Select(d => Epoch.AddDays(d)), await ReadAsync<DateTime>(file, "d", days.Length));
    }

    [Theory]
    [InlineData(DeltaBinaryPacked)]
    [InlineData(ByteStreamSplit)]
    public async Task Integer_backed_decimals(string file) {
        // DECIMAL(18, 2) on INT64, unscaled 1999, -1, 0, 999_999_999_999
        Assert.Equal(new[] { 19.99m, -0.01m, 0m, 9_999_999_999.99m }, await ReadAsync<decimal>(file, "m", 4));
    }

    [Fact]
    public async Task Int8_under_delta() {
        Assert.Equal(new sbyte[] { -128, 127, 0, -1 }, await ReadAsync<sbyte>(DeltaBinaryPacked, "b", 4));
    }

    [Theory]
    [InlineData(ByteStreamSplit)]
    [InlineData(DeltaByteArray)]
    public async Task Uuids(string file) {
        Guid[] guids = {
            Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"), Guid.Empty,
            Guid.Parse("00112233-4455-6677-8899-aabbccddee00"), Guid.Parse("ffeeddcc-bbaa-9988-7766-554433221100")
        };
        Assert.Equal(guids, await ReadAsync<Guid>(file, "u", guids.Length));
    }
}
