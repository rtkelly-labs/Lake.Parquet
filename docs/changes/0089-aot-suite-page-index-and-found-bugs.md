---
title: "The native AOT suite covers page indexes, bloom filters and the upstream bugs it found"
kind: addition
status: fork-only
depends_on: [0048, 0052, 0053, 0055, 0056, 0057, 0058]
---

# 0089 The native AOT suite covers page indexes, bloom filters and the upstream bugs it found

## What and why

Fixups of `lake(0048)` (the native AOT suite) added `api` checks that need changes above it in the stack. Folded
into `lake(0048)` at a rebaseline, they would have left `lake(0048)` and `lake/change/0048` not compiling (the page
index and bloom filter calls are `lake(0057)`'s and `lake(0058)`'s) or failing its own `api` run (the rest are the
upstream bugs those checks found, fixed in `lake(0052)`, `lake(0053)`, `lake(0055)` and `lake(0056)`). A
`fixup! lake(0048)` takes them out of `lake(0048)` and this change puts them back, above everything they need, like
the other per-feature additions to the suite (`lake(0063)`, `lake(0066)`, `lake(0068)`, `lake(0070)`, `lake(0080)`).
None of those is a natural home: each covers other changes.

In the suite's `api` mode (`eng/lake/Lake.Parquet.AotTests/Api.cs`), run natively:

- **Page indexes and bloom filters read** (`lake(0057)`): `data/lake_metadata_features.parquet` (parquet-cpp,
  pyarrow 26), every page of `id` located and bounded as its data, every value of `id` and `s` in their bloom
  filters and fewer than 100 of 1,000 absent ones reported present, in each row group.
- **Page indexes and bloom filters written** (`lake(0058)`): `WritePageIndex` and `BloomFilters` on 1,000 rows in
  pages of 250, read back: four pages located and bounded, every value present, few false positives.
- **INT96 as `BigInteger`** (`lake(0053)`): written and read with `TreatBigIntegersAsDates` off.
- **A parquet-cpp file with what the library never writes** (FLOAT16 needs `lake(0052)` to open): the same file's
  page index and bloom filter offsets, page checksums, data page v2, sorting columns, column orders, size and page
  encoding statistics, FLOAT16, JSON and UUID columns; read, appended to so that its footer is rewritten, and read
  again, every row of every column.
- **DATE** (`lake(0055)`): the `DateTimeDataField` DATE format, among the others, for 1969-07-20 20:17:40 and a
  value just before midnight.
- **Geospatial statistics through a footer rewrite** (`lake(0056)`): the GEOMETRY file appended to, and its bounding
  box and geometry types read again.
- **The IEEE 754 total column order** (FLOAT16 again, `lake(0052)`): `data/floating_orders_nan_count.parquet`
  (apache/parquet-testing) read and kept through a footer rewrite.

The two data files stay embedded from `lake(0048)` (its data README lists them), so this change is code only.

## Evaluation

An autosquash of the stack onto `upstream/master` (`git rebase -i --autosquash`), then at each commit
`dotnet build eng/lake/Lake.Parquet.AotTests` and the `api` mode on the JIT:

| Commit | Build | `api` |
|---|---|---|
| `lake(0048)` before the fixup | does not compile (`ReadOffsetIndexAsync`, `ReadColumnIndexAsync`, `ReadBloomFilterAsync`, `BloomFilter`, `WritePageIndex`, `BloomFilters`) | with those calls removed: throws on INT96 as `BigInteger`, then on FLOAT16; 2 checks fail (DATE, the GEOMETRY rewrite) |
| `lake(0048)` with the fixup | builds | 1,065 of 1,065 |
| `lake(0088)` | builds | 1,102 of 1,102 |
| `lake(0089)` | builds | 1,122 of 1,122: the 20 checks here |

The tree at `lake(0089)` is the tree before the fixup. The check counts the records of `lake(0063)` to `lake(0080)`
give were counted with these 20 checks in `lake(0048)`; at those commits they are 20 lower.

## Upstream

Not applicable: the suite is the fork's.

## Compatibility

Test-only.
