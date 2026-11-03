---
title: "Reading a file passes the caller's token to every asynchronous read"
kind: code
status: fork-only
depends_on: [0011, 0023, 0024, 0035, 0057, 0058, 0086]
evidence: failing-test
---

# 0093 Reading a file passes the caller's token to every asynchronous read

## What and why

- **Problem:** The read path took a `CancellationToken` and dropped it before reaching the input. So cancelling a
  read did not stop a slow stream (a network or object-store stream) mid-read: the read ran until the bytes came or
  the stream failed. Found by IDE0060 (an unused parameter) in the analyzer evaluation (`lake(0092)`). CA2016 did not
  catch it, because the helpers in between took no token, so there was none to pass on. The token was dropped by:
  - `ParquetActor.ValidateFileAsync` (the head and tail magic) and `GoBeforeFooterAsync` (the footer length), called
    by `ParquetReader.CreateAsync` and by `ParquetWriter.CreateAsync` when appending;
  - `ParquetActor.ReadMetadataAsync`, which took a token and read the footer without it;
  - `DataColumnReader`'s dictionary and V1 data pages: `ReadPageDataAsync`, `ReadEncryptedPageAsync` and
    `ICompressor.Decompress`, which read the page from the input;
  - `ParquetRowGroupReader.ReadColumnIndexAsync`, `ReadOffsetIndexAsync` and `ReadBloomFilterAsync`, which took a
    token and ignored it.
- **Change:** the token is passed on, every step of the way:
  - `StreamExtensions.ReadBytesExactlyAsync` and `ReadInt32Async` take an optional `CancellationToken` and pass it
    to `ReadExactlyAsync` (or `ReadAsync`, before .NET 7).
  - `ICompressor.Decompress` and `DefaultCompressor.Decompress` take an optional `CancellationToken`. Each private
    `*Decompress` method, and `ReadRestAsync`, take it and pass it to their reads (`CopyToAsync`, `ReadExactlyAsync`,
    and Brotli's `ReadAsync`).
  - `ParquetActor.ValidateFileAsync` and `GoBeforeFooterAsync` take an optional `CancellationToken`. `ParquetReader`,
    `ParquetWriter` (append) and `ReadMetadataAsync` pass theirs.
  - `DataColumnReader.ReadPageDataAsync` and `ReadEncryptedPageAsync` take the column read's token, and pass it on.
    A V2 data page, read from the input with the token already, passes it to `Decompress` too.
  - `ParquetRowGroupReader.ReadIndexModuleAsync` takes the token. The three index and filter readers pass theirs to
    it and to `ReadBytesExactlyAsync`.

  Only tokens change. Page headers, and a bloom filter's header when the file gives no `bloom_filter_length` or is
  encrypted, are still read synchronously through the Thrift reader, as upstream reads every page header.

  `ParquetWriter.PrepareFileAsync` holds a stripped branch (`else:_footer == null`, `eng/lake/strip-members.json`).
  Its hash is refreshed because the method's append branch now passes the token; the stripped branch is unchanged.

## Evaluation

- **Tests** (`Reader/ReadTokenTest`, 8), through an input that records the token of every asynchronous read:
  - for a file written with no compression, Snappy, Gzip, Brotli, Zstd and LZ4, and for an encrypted one: opening
    it, reading both columns and reading a column index, an offset index and a bloom filter, all with one token, pass
    that token to every read;
  - appending to a file reads its footer with the writer's token.
- **Without the change:** all eight fail: the magic and footer reads carry `CancellationToken.None`.
- **Suite:** all pass on net8.0 and net10.0.

## Upstream

Upstream has the same code, except for the reads the fork adds (encryption, the page index, bloom filters, rented
decompression buffers). A person may propose the upstream part from `lake/change/0093-reads-pass-on-their-token`.

## Compatibility

No public API changes. Every changed signature is internal or private (`StreamExtensions` and `ICompressor` are
internal types), except `ParquetActor.ValidateFileAsync`, which is `protected` on a class whose only constructor is
internal; it gains an optional parameter. Reads that are not cancelled behave as before. A cancelled token now stops
a read with `OperationCanceledException` where the stream honours it.
