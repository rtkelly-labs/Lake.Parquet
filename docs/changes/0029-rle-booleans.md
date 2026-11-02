---
title: "RLE-encoded boolean pages"
kind: code
status: fork-only
depends_on: []
---

# 0029 RLE-encoded boolean pages

## What and why

parquet-cpp writes booleans in data page v2 with the RLE encoding, which is one bit wide and, in a data page,
prefixed with its length. The reader decoded them with the column's type length as the bit width (0 for
booleans) and without the prefix, and divided by zero.

## Evaluation

- **Found by** the conformance harness's reverse direction.
- **Test:** `RleBooleanPagesTest` reads `data/parquet-cpp/rle_booleans_v2.parquet`, a required boolean column in
  data page v2 written by parquet-cpp; it throws `DivideByZeroException` without the change.
- **Alone:** on upstream `658e1ca` with only this change (no `depends_on`), the test passes, and fails with
  `src/Parquet` reverted.
- **Suite:** the whole suite passes with it (with every change of the stack, 809 passed, 3 skipped, on net8.0 and
  net10.0), and the conformance harness's 2,000 cases pass in both directions.
- **Fixture:** `rle_booleans_v2.parquet` (207 bytes, `created_by` "parquet-cpp-arrow version 25.0.1") was written
  by ParquetSharp 25.0.1.1 with this .NET 10 file-based program, `dotnet run gen.cs -- <dir>`; it writes the same
  bytes on every run:

  ```csharp
  #:package ParquetSharp@25.0.1.1
  using ParquetSharp;
  using ParquetSharp.Schema;

  // a required boolean column in data page v2, which parquet-cpp encodes RLE
  using var root = new GroupNode("schema", Repetition.Required, [
      new PrimitiveNode("b", Repetition.Required, LogicalType.None(), PhysicalType.Boolean)]);
  using WriterProperties properties = new WriterPropertiesBuilder().DataPageVersion(ParquetDataPageVersion.V2).Build();
  using var file = new ParquetFileWriter(Path.Combine(args[0], "rle_booleans_v2.parquet"), root, properties);
  using(RowGroupWriter rg = file.AppendRowGroup())
  using(var w = (ColumnWriter<bool>)rg.NextColumn())
      w.WriteBatch([true, false, false, true, true, true, false, true, false]);
  file.Close();
  ```

## Upstream

Not yet proposed. A bug in upstream's own code, reproducible on upstream `master` with files from parquet-cpp
(pyarrow and parquet-mr write the same layouts). Its test reads a committed parquet-cpp fixture and needs no new
test dependency. A person proposes it from `lake/change/0029-rle-booleans` (`lake-stack branches`,
docs/maintaining.md).

## Compatibility

None: pages that failed now read.
