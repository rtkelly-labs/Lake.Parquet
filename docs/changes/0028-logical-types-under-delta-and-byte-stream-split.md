---
title: "Logical types under `DELTA_*` and `BYTE_STREAM_SPLIT` encodings"
kind: code
status: fork-only
depends_on: []
---

# 0028 Logical types under `DELTA_*` and `BYTE_STREAM_SPLIT` encodings

## What and why

Other writers use DELTA_BINARY_PACKED, BYTE_STREAM_SPLIT and DELTA_BYTE_ARRAY for columns whose CLR type is not
their physical type: parquet-mr's v2 writer delta-encodes every INT32 and INT64 column, timestamps and decimals
included. Those decoders only produce physical values, so reading a timestamp, date, decimal, int8/uint8, UUID
or fixed-length column so encoded threw `NotSupportedException`. Such pages are now decoded to their physical
values, laid out as PLAIN, and converted by the PLAIN decoder, as PLAIN pages are.

## Evaluation

- **Found by** the conformance harness's reverse direction (parquet-cpp writes, the library reads): every
  such column with a non-plain encoding failed.
- **Test:** `ForeignEncodingsTest` reads committed files written by parquet-cpp, one encoding per file:
  timestamps (`TIMESTAMP(MICROS)` on INT64), dates, and `DECIMAL(18, 2)` on INT64 under delta and byte stream
  split, int8 under delta, and UUIDs under byte stream split and delta byte array
  (`data/parquet-cpp/logical_types_{delta_binary_packed,byte_stream_split,delta_byte_array}.parquet`); all nine
  cases throw without the change.
- **Alone:** on upstream `658e1ca` with only this change (no `depends_on`), the tests pass, and all fail with
  `src/Parquet` reverted.
- **Suite:** the whole suite passes with it (with every change of the stack, 809 passed, 3 skipped, on net8.0 and
  net10.0), and the conformance harness's 2,000 cases pass in both directions.
- **Fixtures:** `logical_types_delta_binary_packed.parquet` (1,607 bytes), `logical_types_byte_stream_split.parquet`
  (899 bytes) and `logical_types_delta_byte_array.parquet` (363 bytes), `created_by` "parquet-cpp-arrow version
  25.0.1", were written by ParquetSharp 25.0.1.1 with this .NET 10 file-based program, `dotnet run gen.cs -- <dir>`;
  it writes the same bytes on every run:

  ```csharp
  #:package ParquetSharp@25.0.1.1
  using System.Runtime.InteropServices;
  using ParquetSharp;
  using ParquetSharp.Schema;

  // timestamp, date, decimal, int8 and UUID columns under DELTA_BINARY_PACKED, BYTE_STREAM_SPLIT and DELTA_BYTE_ARRAY
  long[] micros = [0, 1_000_000, -5, 1_700_000_000_000_000];
  int[] days = [0, 1, -1, 19_000];
  long[] unscaled = [1999, -1, 0, 999_999_999_999];
  int[] int8s = [-128, 127, 0, -1];
  byte[][] uuids = new[] { "00112233-4455-6677-8899-aabbccddeeff", "00000000-0000-0000-0000-000000000000",
      "00112233-4455-6677-8899-aabbccddee00", "ffeeddcc-bbaa-9988-7766-554433221100" }
      .Select(g => Guid.Parse(g).ToByteArray(bigEndian: true)).ToArray();

  PrimitiveNode Ts() => new("ts", Repetition.Required, LogicalType.Timestamp(true, TimeUnit.Micros), PhysicalType.Int64);
  PrimitiveNode Date() => new("d", Repetition.Required, LogicalType.Date(), PhysicalType.Int32);
  PrimitiveNode Dec() => new("m", Repetition.Required, LogicalType.Decimal(18, 2), PhysicalType.Int64);
  PrimitiveNode Int8() => new("b", Repetition.Required, LogicalType.Int(8, true), PhysicalType.Int32);
  PrimitiveNode Uuid() => new("u", Repetition.Required, LogicalType.Uuid(), PhysicalType.FixedLenByteArray, 16);

  void Write(string name, Encoding encoding, PrimitiveNode[] columns, Action<RowGroupWriter> write) {
      using var root = new GroupNode("schema", Repetition.Required, columns);
      WriterPropertiesBuilder builder = new();
      foreach(PrimitiveNode c in columns)
          builder = builder.DisableDictionary(c.Name).Encoding(c.Name, encoding);
      using WriterProperties properties = builder.Build();
      using var file = new ParquetFileWriter(Path.Combine(args[0], name), root, properties);
      using(RowGroupWriter rg = file.AppendRowGroup())
          write(rg);
      file.Close();
  }

  void Longs(RowGroupWriter rg, long[] values) { using var w = (ColumnWriter<long>)rg.NextColumn(); w.WriteBatch(values); }
  void Ints(RowGroupWriter rg, int[] values) { using var w = (ColumnWriter<int>)rg.NextColumn(); w.WriteBatch(values); }
  void Fixed(RowGroupWriter rg, byte[][] values) {
      using var w = (ColumnWriter<FixedLenByteArray>)rg.NextColumn();
      IntPtr block = Marshal.AllocHGlobal(values.Sum(v => v.Length));
      try {
          var pointers = new FixedLenByteArray[values.Length];
          for(int i = 0, offset = 0; i < values.Length; offset += values[i].Length, i++) {
              Marshal.Copy(values[i], 0, block + offset, values[i].Length);
              pointers[i] = new FixedLenByteArray(block + offset);
          }
          w.WriteBatch(pointers);
      } finally {
          Marshal.FreeHGlobal(block);
      }
  }

  Write("logical_types_delta_binary_packed.parquet", Encoding.DeltaBinaryPacked, [Ts(), Date(), Dec(), Int8()],
      rg => { Longs(rg, micros); Ints(rg, days); Longs(rg, unscaled); Ints(rg, int8s); });
  Write("logical_types_byte_stream_split.parquet", Encoding.ByteStreamSplit, [Ts(), Date(), Dec(), Uuid()],
      rg => { Longs(rg, micros); Ints(rg, days); Longs(rg, unscaled); Fixed(rg, uuids); });
  Write("logical_types_delta_byte_array.parquet", Encoding.DeltaByteArray, [Uuid()], rg => Fixed(rg, uuids));
  ```

## Upstream

Not yet proposed. A bug in upstream's own code, reproducible on upstream `master` with files from parquet-cpp
(pyarrow and parquet-mr write the same layouts). Its tests read committed parquet-cpp fixtures and need no new
test dependency. A person proposes it from `lake/change/0028-logical-types-under-delta-and-byte-stream-split`
(`lake-stack branches`, docs/maintaining.md).

## Compatibility

None: pages that failed now read.
