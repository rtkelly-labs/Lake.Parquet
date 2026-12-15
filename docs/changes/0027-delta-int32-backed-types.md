---
title: "`DELTA_BINARY_PACKED` for int16, uint16 and uint32 columns"
kind: code
status: fork-only
depends_on: []
---

# 0027 `DELTA_BINARY_PACKED` for int16, uint16 and uint32 columns

## What and why

`short`, `ushort` and `uint` are stored as INT32, whose DELTA_BINARY_PACKED deltas are 32-bit two's complement,
and whose first value and min deltas are zigzag varints of 32-bit integers. The encoder computed deltas in the
values' own width: wrapping at 16 bits for `short`/`ushort`, unsigned for `uint`, whose first value and min
deltas it wrote as 64-bit varints. Parquet.Net read its own files back, but other readers did not:
`[-32768, 32767, 0]` read back in parquet-cpp as `[-32768, -32769, -65536]`, and a `uint` column starting at
`uint.MaxValue` failed in parquet-cpp ("Unexpected end of stream: InitHeader EOF"). The values are now widened to
`int` to encode, and decoded as `int` then narrowed.

## Evaluation

- **Found by** the conformance harness (`lake(0032)`). Reproduced on upstream `master` at `658e1ca`.
- **Test:** `DeltaInt32BackedTypesTest`. `Short_extremes`, `Ushort_extremes` (extremes of `short` and `ushort`) and
  `Uints_keep_their_bits` (`uint` deltas larger than `int.MaxValue`) write the column uncompressed with the
  hint, read the data page's values out of the file (its `PageHeader`, through the internal Thrift reader), and
  decode them with a small decoder written from the spec, in the test, that wraps at 32 bits and refuses
  varints wider than 32 bits, as parquet-cpp does; the values must be the columns' INT32 values. They fail
  without the change (wrong values for `short`/`ushort`, a 33-bit varint for `uint`). Then the library reads
  the file back. `Shorts_and_ushorts_from_parquet_cpp` and `Uints_from_parquet_cpp` read the same values from
  `data/parquet-cpp/delta_binary_packed_int16.parquet` and `delta_binary_packed_uint32.parquet`, written by
  parquet-cpp; they pass with or without the change (upstream already read these files right) and guard the
  decoding half.
- **Alone:** on upstream `658e1ca` with only this change (no `depends_on`), the tests pass, and the three write
  tests fail with `src/Parquet` reverted.
- **Suite:** the whole suite passes with it (with every change of the stack, 809 passed, 3 skipped, on net8.0 and
  net10.0), and the conformance harness's 2,000 cases pass in both directions.
- **Fixtures:** `delta_binary_packed_int16.parquet` (533 bytes) and `delta_binary_packed_uint32.parquet` (722
  bytes), `created_by` "parquet-cpp-arrow version 25.0.1", were written by ParquetSharp 25.0.1.1 with this .NET 10
  file-based program, `dotnet run gen.cs -- <dir>`; it writes the same bytes on every run:

  ```csharp
  #:package ParquetSharp@25.0.1.1
  using ParquetSharp;
  using ParquetSharp.Schema;

  // int16, uint16 and uint32 (INT32) columns under DELTA_BINARY_PACKED
  void Write(string name, (string Column, LogicalType Type, int[] Values)[] columns) {
      using var root = new GroupNode("schema", Repetition.Required,
          columns.Select(c => (Node)new PrimitiveNode(c.Column, Repetition.Required, c.Type, PhysicalType.Int32)).ToArray());
      WriterPropertiesBuilder builder = new();
      foreach(var c in columns)
          builder = builder.DisableDictionary(c.Column).Encoding(c.Column, Encoding.DeltaBinaryPacked);
      using WriterProperties properties = builder.Build();
      using var file = new ParquetFileWriter(Path.Combine(args[0], name), root, properties);
      using(RowGroupWriter rg = file.AppendRowGroup()) {
          foreach(var c in columns) {
              using var w = (ColumnWriter<int>)rg.NextColumn();
              w.WriteBatch(c.Values);
          }
      }
      file.Close();
  }

  Write("delta_binary_packed_int16.parquet", [
      ("s", LogicalType.Int(16, true), [short.MinValue, short.MaxValue, 0, -1, short.MinValue]),
      ("u", LogicalType.Int(16, false), [0, ushort.MaxValue, 1, 40000, 0])]);
  Write("delta_binary_packed_uint32.parquet", [
      ("ui", LogicalType.Int(32, false), Enumerable.Range(0, 300)
          .Select(i => unchecked((int)(i % 3 == 0 ? uint.MaxValue - (uint)i : (uint)i * 7))).ToArray())]);
  ```

## Upstream

Not yet proposed. A bug in upstream's own code, reproducible on upstream `master`. Its tests need no new test
dependency: the write tests decode the page by the spec, and the read tests use committed parquet-cpp fixtures.
A person proposes it from `lake/change/0027-delta-int32-backed-types` (`lake-stack branches`,
docs/maintaining.md).

## Compatibility

Int16/uint16/uint32 DELTA_BINARY_PACKED files written by upstream Parquet.Net with large deltas, or `uint` columns
whose first value or a block's (unsigned) min delta is 2^31 or more, are not valid Parquet: parquet-cpp reads wrong values from them or refuses them.
The library still reads them back as it wrote them: decoding in 32 bits wraps the same way (checked with the
three tests' values written by upstream `658e1ca` and read with this change).
