---
title: "Asynchronous writes make no synchronous calls on the output, and pass on their token"
kind: code
status: fork-only
depends_on: [0024, 0058]
evidence: failing-test
---

# 0089 Asynchronous writes make no synchronous calls on the output, and pass on their token

## What and why

- **Problem:** `DataColumnWriter.CompressAndWriteAsync` called `_stream.Flush()` before each page header, so every
  asynchronous write made one synchronous call on the output per page. A stream that refuses synchronous I/O
  threw: ASP.NET Core's response body does, by default (`AllowSynchronousIO = false`), with
  `InvalidOperationException: Synchronous operations are disallowed`. Streams that allow it blocked a thread on each
  page. Found by CA1849 in the analyzer evaluation; a probe through a stream recording synchronous calls saw two, both
  this flush, for a two-column file.

  The same method copied the page header to the output without the caller's token
  (`headerMs.CopyToAsync(_stream)`), so cancelling a column write did not reach the output's header writes.
  `ThriftFooter.WriteAsync` did the same for the footer (CA2016 for both).
- **Change:**
  - `_stream.Flush()` becomes `await _stream.FlushAsync(cancellationToken)`. The flush stays where it is. It has
    been removed twice: in 4.9.1 (restored in `abdd0c45` because a caller's code hung) and in 4.18.0 (restored in
    4.18.1, `fbd4a534`, "reverting #423 as it introducing some side effects that prevent from generating correct
    files").
  - `headerMs.CopyToAsync(_stream)` becomes `headerMs.CopyToAsync(_stream, cancellationToken)`.
  - `ThriftFooter.WriteAsync`'s `ms.CopyToAsync(s)` becomes `ms.CopyToAsync(s, cancellationToken)`. Its one caller,
    `ParquetWriter.DisposeAsync`, has no token, so this changes nothing today; it keeps the method honest for the
    analyzer gate.

## Evaluation

- **Tests** (`Writer/AsyncOnlyStreamTest`, 2), through an output that throws on any synchronous write or flush and
  records each asynchronous call's token:
  - a two-column file is written and reads back;
  - every call made while writing a column carries that column write's token.
- **Without the change:** both fail with `InvalidOperationException: Synchronous operations are disallowed`. With
  the flush fixed and the header copy left without its token, the second fails.
- **Suite:** all pass on net8.0 and net10.0.

## Upstream

Upstream has the same code. A person may propose it from `lake/change/0089-async-writes-stay-async`: the bug is
reachable by anyone writing a file straight to an ASP.NET Core response.

## Compatibility

None for streams that allowed synchronous I/O: the flush happens at the same point, asynchronously. Streams that
refused it now work.
