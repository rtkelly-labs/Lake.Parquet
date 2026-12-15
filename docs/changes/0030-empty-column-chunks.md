---
title: "Empty column chunks"
kind: code
status: fork-only
depends_on: []
---

# 0030 Empty column chunks

## What and why

A row group of no rows, as parquet-cpp writes it, has column chunks with no pages and no page offsets. Finding
a chunk's first page took the minimum of its non-zero offsets, of which there were none, and threw. A chunk
with no values is now read as empty without looking for pages.

## Evaluation

- **Found by** the conformance harness's reverse direction.
- **Test:** `EmptyRowGroupTest` reads `data/parquet-cpp/empty_row_group_v1.parquet` and `empty_row_group_v2.parquet`,
  written by parquet-cpp without a dictionary in data pages v1 and v2: an optional INT64 column, an empty row
  group, then one of `[7, null]`. Reading the empty one throws ("Sequence contains no elements") without the
  change.
- **Alone:** on upstream `658e1ca` with only this change (no `depends_on`), the tests pass, and both fail with
  `src/Parquet` reverted.
- **Suite:** the whole suite passes with it (with every change of the stack, 809 passed, 3 skipped, on net8.0 and
  net10.0), and the conformance harness's 2,000 cases pass in both directions.
- **Fixtures:** `empty_row_group_v1.parquet` (302 bytes) and `empty_row_group_v2.parquet` (303 bytes), `created_by`
  "parquet-cpp-arrow version 25.0.1", were written by ParquetSharp 25.0.1.1 with this .NET 10 file-based program,
  `dotnet run gen.cs -- <dir>`; it writes the same bytes on every run:

  ```csharp
  #:package ParquetSharp@25.0.1.1
  using ParquetSharp;
  using ParquetSharp.Schema;

  // an optional INT64 column: a row group of no rows (no pages without a dictionary), then one of [7, null]
  foreach((string name, ParquetDataPageVersion version) in new[] { ("v1", ParquetDataPageVersion.V1), ("v2", ParquetDataPageVersion.V2) }) {
      using var root = new GroupNode("schema", Repetition.Required, [
          new PrimitiveNode("v", Repetition.Optional, LogicalType.None(), PhysicalType.Int64)]);
      using WriterProperties properties = new WriterPropertiesBuilder().DisableDictionary().DataPageVersion(version).Build();
      using var file = new ParquetFileWriter(Path.Combine(args[0], $"empty_row_group_{name}.parquet"), root, properties);
      using(RowGroupWriter empty = file.AppendRowGroup())
      using(var w = (ColumnWriter<long>)empty.NextColumn())
          w.WriteBatch(Array.Empty<long>());
      using(RowGroupWriter rg = file.AppendRowGroup())
      using(var w = (ColumnWriter<long>)rg.NextColumn())
          w.WriteBatch(2, new short[] { 1, 0 }, null, new long[] { 7 });
      file.Close();
  }
  ```

## Upstream

Not yet proposed. A bug in upstream's own code, reproducible on upstream `master` with files from parquet-cpp
(pyarrow and parquet-mr write the same layouts). Its tests read committed parquet-cpp fixtures and need no new
test dependency. A person proposes it from `lake/change/0030-empty-column-chunks` (`lake-stack branches`,
docs/maintaining.md).

## Compatibility

None.
