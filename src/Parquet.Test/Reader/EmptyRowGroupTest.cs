using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace Parquet.Test.Reader;

/// <summary>Row groups of no rows, as parquet-cpp writes them.</summary>
public class EmptyRowGroupTest : TestBase {

    /// <summary>
    /// A row group with no rows: without a dictionary, parquet-cpp writes its column chunks with no pages and no page
    /// offsets, and finding the first page took the minimum of no offsets. data/parquet-cpp/empty_row_group_*.parquet
    /// were written by parquet-cpp: an optional INT64 column, an empty row group, then one of [7, null]
    /// (docs/changes/0030-*.md).
    /// </summary>
    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public async Task Empty_row_groups(string dataPageVersion) {
        using Stream file = OpenTestFile($"parquet-cpp/empty_row_group_{dataPageVersion}.parquet");
        await using ParquetReader reader = await ParquetReader.CreateAsync(file);
        Assert.Equal(2, reader.RowGroupCount);
        using(ParquetRowGroupReader empty = reader.OpenRowGroupReader(0)) {
            Assert.Equal(0, empty.RowCount);
            await empty.ReadRawAsync<long>(reader.Schema.GetDataFields()[0], new long[1], new int[1], null);
        }
        using ParquetRowGroupReader rowGroup = reader.OpenRowGroupReader(1);
        long[] values = new long[2];
        int[] definitions = new int[2];
        await rowGroup.ReadRawAsync<long>(reader.Schema.GetDataFields()[0], values, definitions, null);
        Assert.Equal(7L, values[0]);
        Assert.Equal(new[] { 1, 0 }, definitions);
    }
}
