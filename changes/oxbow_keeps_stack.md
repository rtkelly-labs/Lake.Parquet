---
slug: oxbow_keeps_stack
title: "Oxbow keeps the stack; Lake.Stack is removed"
kind: addition
status: fork-only
depends_on: [fork_branch_main, conformance_native_types]
group: Foundation
---

# Oxbow keeps the stack; Lake.Stack is removed

## What and why

The stack was kept by `eng/lake/Lake.Stack`, a tool written for this fork. Its process is now
[Oxbow](https://github.com/rtkelly-labs/oxbow)'s, which does the same for any fork, and upstream's repository has
been deleted, so most of what Lake.Stack did (rebaselining onto a newer upstream, syncing, promoting, moving
branches after a rebaseline) has nothing left to do. This change removes Lake.Stack and its tests, and moves the
rest of the repository onto Oxbow's model.

- **The stack itself** was rewritten before this change, with the final tree unchanged at every step: the 37
  pending fixups folded (`oxbow fold`), every change renamed from its number to a three-word slug and its record
  moved from `docs/changes/NNNN-name.md` to `changes/<slug>.md` (`oxbow adopt-records`), the dependencies a replay
  needs added to 11 records, and the changes put in the derived order (`oxbow order`). The previous stack is
  the tag `lake/stack/<date>-<sha>` made when it was replaced.
- **`eng/lake/Lake.Stack` and `eng/lake/Lake.Stack.Tests` are deleted.**
- **`lake.yml`** checks out Oxbow at a pinned commit (`OXBOW_REF`) and runs it from source: `oxbow check-pr` on a
  pull request, `oxbow check` on a push, `oxbow verify --list` and `oxbow verify --change` for the change matrix.
  Nothing fetches upstream's repository any more: the stack's base is `origin/original-master`, upstream's last
  commit. `lake-bench.yml` takes its baseline from the same branch.
- **`commitlint.config.mjs` and `cliff.toml`** take `lake(three_word_slug): title`.
- **`AGENTS.md`, `README.md` and the package's README** describe the stack as Oxbow keeps it and point at
  `changes/`.
- **Comments** that named a change by number name it by slug.

What Lake.Stack did and Oxbow does not yet: the `lake/change/*` branches (a change alone on upstream, for an
upstream pull request) and the `lake/history/*` refs (each published version of a change). Both are left as
Lake.Stack last wrote them, under the old numbers. With upstream gone there is nothing to propose a change to.

## Evidence

On the rewritten stack, with Oxbow at the pinned commit:

- `oxbow check --upstream origin/original-master --prefix lake` passes.
- `git diff` between the stack before and after the rewrite shows nothing outside `docs/changes` and `changes`.
- `oxbow verify` proves `writer_double_dispose` and `bss_int16_columns` each alone: upstream's suite passes with
  the change and fails without its code.

## Compatibility

No effect on the package: nothing under `src/Parquet` changes.

## Upstream

Fork-only: it is the fork's own tooling.
