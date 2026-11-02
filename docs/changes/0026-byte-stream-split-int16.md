---
title: "`BYTE_STREAM_SPLIT` for int16 and uint16 columns"
kind: code
status: fork-only
depends_on: []
---

# 0026 `BYTE_STREAM_SPLIT` for int16 and uint16 columns

## What and why

`short` and `ushort` columns are stored as INT32, so BYTE_STREAM_SPLIT splits them into four streams, as `int`.
The encoder split their two in-memory bytes instead, so every such file was invalid for other readers:
parquet-cpp rejects it ("ByteStreamSplit data size not aligned with type INT32 and byte width: 4"), and
files where the sizes happened to align read back as garbage. Values are now widened to `int` (sign- or
zero-extended) to encode, and decoded as four INT32 streams, then narrowed.

Reading valid files (four streams, from parquet-cpp, pyarrow or parquet-mr) was already right: the old decoder
took streams 0 and 1 of `n` values each, which are the low two bytes of every INT32. The decoding half of the
change gives the same values for them; what it changes is that it requires four streams (see Compatibility).

## Evaluation

- **Found by** the conformance harness (`lake(0032)`): parquet-cpp could not read int16/uint16 columns
  written with `EncodingHint.ByteSplitStream`. Reproduced on upstream `master` at `658e1ca` with no fork change:
  parquet-cpp fails on a three-value `short` column.
- **Test:** `ByteStreamSplitInt16Test`. `Shorts_are_split_as_int32` and `Ushorts_are_split_as_int32` write the
  column uncompressed with the hint, read the data page's values out of the file (its `PageHeader`, through
  the internal Thrift reader) and assert they are exactly the spec's layout, four streams where stream `j` holds
  byte `j` of every little-endian INT32; they fail without the change (the page holds two streams). Then the
  library reads the file back. `Shorts_from_parquet_cpp` and `Ushorts_from_parquet_cpp` read the same values
  from `data/parquet-cpp/byte_stream_split_int16.parquet`, written by parquet-cpp; they pass with or without
  the change (reading valid files was not broken) and guard the decoding half.
- **Alone:** on upstream `658e1ca` with only this change (no `depends_on`), the tests pass, and the two layout
  tests fail with `src/Parquet` reverted.
- **Suite:** the whole suite passes with it (with every change of the stack, 809 passed, 3 skipped, on net8.0 and
  net10.0), and the conformance harness's 2,000 cases pass in both directions.
- **Fixture:** `byte_stream_split_int16.parquet` (399 bytes, `created_by` "parquet-cpp-arrow version 25.0.1") was
  written by ParquetSharp 25.0.1.1 with this .NET 10 file-based program, `dotnet run gen.cs -- <dir>`; it
  writes the same bytes on every run:

  ```csharp
  #:package ParquetSharp@25.0.1.1
  using ParquetSharp;
  using ParquetSharp.Schema;

  // int16 and uint16 (INT32) columns under BYTE_STREAM_SPLIT
  using var root = new GroupNode("schema", Repetition.Required, [
      new PrimitiveNode("s", Repetition.Required, LogicalType.Int(16, true), PhysicalType.Int32),
      new PrimitiveNode("u", Repetition.Required, LogicalType.Int(16, false), PhysicalType.Int32)]);
  using WriterProperties properties = new WriterPropertiesBuilder()
      .DisableDictionary("s").Encoding("s", Encoding.ByteStreamSplit)
      .DisableDictionary("u").Encoding("u", Encoding.ByteStreamSplit).Build();
  using var file = new ParquetFileWriter(Path.Combine(args[0], "byte_stream_split_int16.parquet"), root, properties);
  using(RowGroupWriter rg = file.AppendRowGroup()) {
      using(var s = (ColumnWriter<int>)rg.NextColumn())
          s.WriteBatch([1, -2, 300, short.MinValue, short.MaxValue]);
      using(var u = (ColumnWriter<int>)rg.NextColumn())
          u.WriteBatch([1, 2, 65535, 32768, 0]);
  }
  file.Close();
  ```

## Upstream

Not yet proposed. A bug in upstream's own code, reproducible on upstream `master`. Its tests need no new test
dependency: the write tests check the page against the spec, and the read tests use a committed parquet-cpp
fixture. A person proposes it from `lake/change/0026-byte-stream-split-int16` (`lake-stack branches`,
docs/maintaining.md).

## Compatibility

Int16/uint16 BYTE_STREAM_SPLIT files written by upstream Parquet.Net, or by the fork before this change, hold
two-byte streams, which is not valid Parquet: parquet-cpp rejects them ("ByteStreamSplit data size 6 not aligned
with type INT32 and byte width: 4"). Upstream read them back; with this change, reading them throws
`ArgumentException` ("Source span is too small."), because decoding now expects four streams. Checked with a
three-value `short` column written by upstream `658e1ca` and read with this change. Files written with the hint
opt in to it. Valid files from other writers read as before.
