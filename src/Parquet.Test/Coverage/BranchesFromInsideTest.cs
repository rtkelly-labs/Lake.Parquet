using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Parquet.Schema;
using Xunit;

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
}
