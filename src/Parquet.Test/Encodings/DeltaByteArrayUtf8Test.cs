using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Parquet.Test.Encodings;

/// <summary>
/// DELTA_BYTE_ARRAY prefix lengths count bytes. Strings were rebuilt from prefixes counted in chars and suffixes
/// decoded on their own, so a value sharing a prefix that holds non-ASCII text, or one ending inside a multi-byte
/// character, came back wrong. data/parquet-cpp/delta_byte_array_utf8.parquet was written by parquet-cpp
/// (docs/changes/0031-*.md).
/// </summary>
public class DeltaByteArrayUtf8Test : TestBase {

    [Fact]
    public async Task Shared_prefixes_of_non_ascii_text() {
        string[] values = { "café crème", "café noir", "日本語の本", "日本語の辞書", "😀a", "😀b", "€", "€uro", "" };

        using Stream file = OpenTestFile("parquet-cpp/delta_byte_array_utf8.parquet");
        await using ParquetReader reader = await ParquetReader.CreateAsync(file);
        using ParquetRowGroupReader rowGroup = reader.OpenRowGroupReader(0);
        var read = new ReadOnlyMemory<char>[values.Length];
        await rowGroup.ReadRawAsync<ReadOnlyMemory<char>>(reader.Schema.GetDataFields()[0], read, null, null);
        Assert.Equal(values, read.Select(r => r.ToString()));
    }
}
