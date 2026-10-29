---
slug: parquet_cpp_interop
title: "Interop tests against parquet-cpp"
kind: code
status: fork-only
depends_on: [timestamp_statistics_unit, required_map_repetition, nullable_list_elements, data_page_v2, dictionary_page_offset, uuid_statistics_order, statistics_sort_order, bss_column_statistics, statistics_column_type, zstd_single_copy, array_per_page, tests_on_net8, field_ids_kept, fixed_length_bytes, write_statistics_option, physical_clr_values, legacy_list_shapes, typed_statistics_api, reader_columns_footer, column_sort_order, raw_data_field, validate_header_magic, modular_file_encryption]
group: Verification
---

# Interop tests against parquet-cpp

A test-only change: unit 21 of the review guide that this stack replaced. The
**Commits** named below are where it was first written, on the branch `ccr-87fadcf9-bxi9wr`
(kept as the tag `lake/archive/ccr-87fadcf9`).

## What and why

- **Commits:** `ed5dd6f` (`ParquetCppInteropTest`, ParquetSharp as a test-only package reference), later additions in
  `792c737`.
- **Review:** upstream may not want a native test dependency. The alternative is committed fixture files written by
  parquet-cpp (as units 5, 15 and 20 already do) plus pyarrow checks in the existing Python interop tests.

## Evaluation

- **Without the change:** tests only.
- **With it:** 792 passed, net8.0 and net10.0 (the whole suite, when the unit was verified on upstream `658e1ca` with everything else applied first).

## Upstream

Not yet proposed. Upstream accepts only hand-written issues and pull requests: a person proposes it from
`lake/change/0025-parquet-cpp-interop-tests` (`lake-stack branches`, docs/maintaining.md), using the Review notes above.

## Compatibility

None: a fix or an addition; code that used upstream's API behaves as before.
