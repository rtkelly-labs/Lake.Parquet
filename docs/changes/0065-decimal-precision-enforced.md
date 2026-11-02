---
title: "A decimal wider than its column's precision is refused, not written into a file that breaks its schema"
kind: code
status: fork-only
depends_on: [0037]
evidence: failing-test
---

# 0065 A decimal wider than its column's precision is refused, not written into a file that breaks its schema

## What and why

- **Problem:** the writer checked a decimal only against its physical type, not its column's DECIMAL(precision, scale).
  `DecimalDataField("x", 5, 2)` accepted `12345.6m` and wrote the unscaled 1234560, seven digits in a column declared
  to hold five. The library reads that back, but the file breaks its own schema, and engines that check precision
  reject or misread it. Only a value too wide for the physical type (`decimal.MaxValue` in an INT64) was refused.
  Found while writing Lake.NET's type mapping reference (`docs/lake-parquet/types/decimal.md`).
- **Change:** every `decimal` written to a DECIMAL column, on INT32, INT64 or FIXED_LEN_BYTE_ARRAY, and statistics
  values, must have at most precision − scale integer digits. Otherwise it throws `ParquetException`, as the
  physical-type overflow already did.
- **Not changed here:** digits beyond the scale are left to the encoder, which truncates them as upstream does
  (`1.239m` in decimal(9,2) is 1.23). `lake(0072)` later refuses such values unless
  `ParquetOptions.RoundDecimalsToScale` asks for upstream's truncation.

## Evaluation

- **Tests** (`Types/DecimalWriteFitTest`, 14):
  - too many integer digits are refused on INT32, INT64 and FIXED_LEN_BYTE_ARRAY, including decimal(30,30) of 1;
  - truncation beyond the scale is unchanged;
  - edge values that fit round-trip.
- **Without the change:** the five refusal cases fail.
- **Upstream test changed:** `EndToEndTypeTest.Type_int64_decimal_writes_and_reads` wrote 1234567.88 (seven integer
  digits) into decimal(17,12), which holds five. Its value is now 12345.88. It still tests an INT64-backed decimal of
  the same column.
- **Cost:** the bound, 10^(precision − scale), is computed once per column, and each value is compared with it
  (`value >= bound || value <= -bound`, the same test as `|truncate(value)| >= bound` for an integer bound).
  BenchmarkDotNet 0.15.8, .NET 10.0.13, x64, 1,000,000 nullable decimals (`Data.Decimals`, ±100,000.00, 10% null)
  written through `WriteAsync<decimal>` as `WriteBenchmarks` writes its columns (an ad-hoc class, not kept; launch 1,
  warmup 5, 30 iterations; mean ± sd; allocations unchanged):

  | Column | upstream `658e1ca` | per-value bound (first version) | bound per column |
  |---|---:|---:|---:|
  | decimal(9,2), INT32 | 49.8 ± 1.8 ms | 48.4 ± 2.8 ms | 30.2 ± 1.7 ms |
  | decimal(18,2), INT64 | 59.0 ± 2.8 ms | 80.5 ± 3.7 ms | 40.1 ± 1.6 ms |
  | decimal(18,2), FIXED_LEN_BYTE_ARRAY | 128.0 ± 4.7 ms | 182.8 ± 13.8 ms | 130.4 ± 7.5 ms |

  The fork's columns include the stack's other decimal changes (`lake(0037)`, `lake(0072)`).
- **Suite:** 995 passed, 3 skipped, on net8.0 and net10.0.

## Upstream

Upstream writes such files. A person may propose it from `lake/change/0065-decimal-precision-enforced`.

## Compatibility

A write that produced an invalid file now throws. Values that fit their column are unchanged.
