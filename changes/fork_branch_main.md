---
slug: fork_branch_main
title: "The fork's branch is main"
kind: addition
status: fork-only
depends_on: [line_coverage_gate, aot_regression_suite]
group: Foundation
---

# The fork's branch is main

## What and why

The fork's branch is `main` (Lake.NET decision 1, rtkelly-labs/Lake.NET#88); upstream's stayed `master`.
`lake.yml` builds and publishes from `main`, the stack tooling defaults to `main`, and `AGENTS.md`, `README.md`
and the package's README name it.

This was merged as a fixup of the packaging change (#14). It edits text that later changes added, so it does not
fold into that change without conflicts, and it is kept as a change of its own, after them.

## Evidence

None of its own: `lake-ci` runs on `main` with it.

## Compatibility

No effect on the package.

## Upstream

Fork-only: it is about the fork's own branch.
