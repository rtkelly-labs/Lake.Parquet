using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Parquet.Encodings;
using Parquet.File;
using Parquet.Meta;
using Parquet.Schema;
using Xunit;
using Encoding = Parquet.Meta.Encoding;

namespace Parquet.Test.Coverage;

/// <summary>
/// Branches no public call reaches only because of what another method does first. They stay in the package, since
/// that other method may change, and are run here from the inside, through reflection: each is private.
/// </summary>
public class BranchesFromInsideTest {

    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    // ParquetRowGroupWriter.WriteAsyncInternal's field == null check: its public callers build the column from the
    // field first, which throws for null.
    [Fact]
    public async Task WriteAsyncInternal_refuses_a_null_field() {
        var field = new DataField<int>("id");
        using var ms = new MemoryStream();
        await using ParquetWriter writer = await ParquetWriter.CreateAsync(new ParquetSchema(field), ms);
        using ParquetRowGroupWriter rg = writer.CreateRowGroup();
        using(WritingColumn<int> wc = WritingColumn<int>.NewWritingColumn(field, new ReadOnlyMemory<int>(new[] { 1 }), (ReadOnlyMemory<int>?)null)) {
            MethodInfo write = typeof(ParquetRowGroupWriter).GetMethod("WriteAsyncInternal", Private)!.MakeGenericMethod(typeof(int));
            var task = (Task)write.Invoke(rg, new object?[] { null, wc, null, CancellationToken.None })!;
            ArgumentNullException e = await Assert.ThrowsAsync<ArgumentNullException>(() => task);
            Assert.Equal("field", e.ParamName);
        }
        // nothing was written: the column is still the next one
        await rg.WriteAsync<int>(field, new[] { 1 });
    }

    // SchemaEncoder.GetSystemType's se.Type == null return: its one caller, TryBuildDataField, has already returned
    // for a node without a physical type.
    [Fact]
    public void GetSystemType_of_a_node_without_a_physical_type_is_null() {
        MethodInfo get = typeof(SchemaEncoder).GetMethod("GetSystemType", Private)!;
        var group = new SchemaElement { Name = "g", NumChildren = 1 };
        Assert.Null(get.Invoke(null, new object[] { group, new ParquetOptions() }));
    }

    // ColumnMetrics.GetUsedEncodings's DataPageHeaderV2 branch: this library writes v1 data pages only.
    [Fact]
    public void GetUsedEncodings_lists_a_v2_data_page_encoding() {
        System.Type metricsType = typeof(DataColumnWriter).GetNestedType("ColumnMetrics", BindingFlags.NonPublic)!;
        object metrics = Activator.CreateInstance(metricsType, nonPublic: true)!;
        var pages = (List<PageHeader>)metricsType.GetField("Pages")!.GetValue(metrics)!;
        pages.Add(new PageHeader {
            Type = PageType.DICTIONARY_PAGE,
            DictionaryPageHeader = new DictionaryPageHeader { Encoding = Encoding.PLAIN }
        });
        pages.Add(new PageHeader {
            Type = PageType.DATA_PAGE_V2,
            DataPageHeaderV2 = new DataPageHeaderV2 { Encoding = Encoding.RLE_DICTIONARY }
        });
        var used = (List<Encoding>)metricsType.GetMethod("GetUsedEncodings")!.Invoke(metrics, null)!;
        Assert.Equal(new[] { Encoding.PLAIN, Encoding.RLE_DICTIONARY }, used.OrderBy(e => e));
    }
}
