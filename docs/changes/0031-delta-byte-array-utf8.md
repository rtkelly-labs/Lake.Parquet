---
title: "`DELTA_BYTE_ARRAY` strings with non-ASCII prefixes"
kind: code
status: fork-only
depends_on: []
---

# 0031 `DELTA_BYTE_ARRAY` strings with non-ASCII prefixes

## What and why

DELTA_BYTE_ARRAY prefix lengths count bytes. Strings were rebuilt from prefixes counted in chars and from suffixes
decoded to text on their own, so a value whose shared prefix held non-ASCII text, or ended inside a multi-byte
character, came back corrupted. Values are now rebuilt as UTF-8 bytes, then decoded whole.

## Evaluation

- **Found by** the conformance harness's reverse direction (strings with supplementary and BMP characters).
- **Test:** `DeltaByteArrayUtf8Test` reads `data/parquet-cpp/delta_byte_array_utf8.parquet`, strings sharing
  prefixes in French, Japanese, emoji and the euro sign, written by parquet-cpp; without the change reading
  it throws `ArgumentOutOfRangeException`.
- **Alone:** on upstream `658e1ca` with only this change (no `depends_on`), the test passes, and fails with
  `src/Parquet` reverted.
- **Suite:** the whole suite passes with it (with every change of the stack, 809 passed, 3 skipped, on net8.0 and
  net10.0), and the conformance harness's 2,000 cases pass in both directions.
- **Fixture:** `delta_byte_array_utf8.parquet` (333 bytes, `created_by` "parquet-cpp-arrow version 25.0.1") was
  written by ParquetSharp 25.0.1.1 with this .NET 10 file-based program, `dotnet run gen.cs -- <dir>`; it writes
  the same bytes on every run:

  ```csharp
  #:package ParquetSharp@25.0.1.1
  using System.Runtime.InteropServices;
  using ParquetSharp;
  using ParquetSharp.Schema;

  // strings sharing non-ASCII prefixes under DELTA_BYTE_ARRAY
  string[] values = ["café crème", "café noir", "日本語の本", "日本語の辞書", "😀a", "😀b", "€", "€uro", ""];
  using var root = new GroupNode("schema", Repetition.Required, [
      new PrimitiveNode("s", Repetition.Required, LogicalType.String(), PhysicalType.ByteArray)]);
  using WriterProperties properties = new WriterPropertiesBuilder().DisableDictionary("s").Encoding("s", Encoding.DeltaByteArray).Build();
  using var file = new ParquetFileWriter(Path.Combine(args[0], "delta_byte_array_utf8.parquet"), root, properties);
  using(RowGroupWriter rg = file.AppendRowGroup())
  using(var w = (ColumnWriter<ByteArray>)rg.NextColumn()) {
      byte[][] bytes = values.Select(System.Text.Encoding.UTF8.GetBytes).ToArray();
      IntPtr block = Marshal.AllocHGlobal(bytes.Sum(b => b.Length));
      try {
          var arrays = new ByteArray[bytes.Length];
          for(int i = 0, offset = 0; i < bytes.Length; offset += bytes[i].Length, i++) {
              Marshal.Copy(bytes[i], 0, block + offset, bytes[i].Length);
              arrays[i] = new ByteArray(block + offset, bytes[i].Length);
          }
          w.WriteBatch(arrays);
      } finally {
          Marshal.FreeHGlobal(block);
      }
  }
  file.Close();
  ```

## Upstream

Not yet proposed. A bug in upstream's own code, reproducible on upstream `master` with files from parquet-cpp
(pyarrow and parquet-mr write the same layouts). Its test reads a committed parquet-cpp fixture and needs no new
test dependency. A person proposes it from `lake/change/0031-delta-byte-array-utf8` (`lake-stack branches`,
docs/maintaining.md).

## Compatibility

None: values that were corrupted now read correctly.
