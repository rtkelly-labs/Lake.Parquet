using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Parquet.Test.Reader;

/// <summary>Boolean data pages as parquet-cpp writes them.</summary>
public class RleBooleanPagesTest : TestBase {

    /// <summary>
    /// parquet-cpp writes booleans in data page v2 with the RLE encoding: one bit wide and, in a data page, prefixed
    /// with its length. Reading them with the type length as the bit width (0) divided by zero.
    /// data/parquet-cpp/rle_booleans_v2.parquet was written by parquet-cpp (docs/changes/0029-*.md).
    /// </summary>
    [Fact]
    public async Task Rle_booleans_in_data_page_v2() {
        bool[] values = { true, false, false, true, true, true, false, true, false };

        using Stream file = OpenTestFile("parquet-cpp/rle_booleans_v2.parquet");
        await using ParquetReader reader = await ParquetReader.CreateAsync(file);
        using ParquetRowGroupReader rowGroup = reader.OpenRowGroupReader(0);
        bool[] read = new bool[values.Length];
        await rowGroup.ReadRawAsync<bool>(reader.Schema.GetDataFields()[0], read, null, null);
        Assert.Equal(values, read);
    }
}
