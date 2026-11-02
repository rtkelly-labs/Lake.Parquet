---
title: "Legacy list shapes and name-matched deserialization"
kind: code
status: fork-only
depends_on: [0004]
upstream_unit: "15"
---

# 0018 Legacy list shapes and name-matched deserialization

A feature: unit 15 of the review guide that this stack replaced. The
**Commits** named below are where it was first written, on the branch `ccr-87fadcf9-bxi9wr`
(kept as the tag `lake/archive/ccr-87fadcf9`).

## What and why

- **Commits:** parts of `ff03dcc` (`SchemaEncoder.TryBuildList`/`TryBuildStruct`, `ParquetSerializer.MakeForReading`
  and `LogicalPaths`, `LegacyListTest`, `data/legacy/*.parquet`).
- **Problem:** the backward-compatibility rules 2 and 4 of LogicalTypes.md (a repeated group with several fields, or
  one field and named `array` or `<list>_tuple`, *is* the element) were not applied; and when a file's list group
  names differ from the class's (`array`, `bag`), `ParquetSerializer` found no column and silently left the property
  null.
- **Review — behaviour change:** for such files the decoded schema changes from `List<int>` (the inner field as element)
  to `List<struct { item }>` (the spec's reading). Code that relied on the old shape breaks; it was wrong per the
  spec, but upstream must agree. The name fallback in `MakeForReading` is a second, separable PR.
- **Cost:** the fallback builds the class's and the file's logical paths once per row group, when the first field
  needs them, and looks the file's up in a dictionary (the first field with each path, as a search in schema order
  finds it), not once per unmatched field. BenchmarkDotNet (launch 1, warmup 5, 30 iterations, .NET 10.0.13, ad-hoc
  class not kept): deserializing one row group of 300 `List<int>` properties from a file whose list groups are named
  `bag`/`array` took 13.07 ms and 25.95 MB when the paths were rebuilt per field, 5.24 ms and 6.42 MB built once.
- **Not covered:** rule 3 of today's LogicalTypes.md (a repeated group whose one field is itself repeated is the
  element) is applied only when the group is named `array` or `<list>_tuple`; otherwise the inner repeated field is
  read as the element. No test file of that shape is known.

## Evaluation

- **Without the change:** 4 of 6 in `LegacyListTest` fail (the other 2 are shapes that already worked).
- **With it:** 705 passed (the whole suite, when the unit was verified on upstream `658e1ca` with 4 applied first).

## Upstream

Not yet proposed. Upstream accepts only hand-written issues and pull requests: a person proposes it from
`lake/change/0018-legacy-list-shapes` (`lake-stack branches`, docs/maintaining.md), using the Review notes above.

## Compatibility

Files with legacy list shapes decode to the spec's reading, which differs from upstream's (see Review notes).
