# How the history is kept


`main` is a **rebased stack**, not a merge history:

```text
aloneguid/parquet-dotnet master   A - B - C - ... - U          upstream's commits, as upstream wrote them
rtkelly-labs/parquet-dotnet main                      \- 0001 - 0002 - ... - 0025
                                                         packaging   one commit per change
```

- **Upstream's history is preserved exactly.** Every upstream commit is in `main` with its own hash,
  author and date; nothing upstream wrote is squashed or rewritten.
- **The fork's own work is one commit per change, on top.** `lake(0001)` is the packaging, CI and docs;
  each later `lake(NNNN)` commit is one change, with its record in `docs/changes/` in the same commit.
  `git log upstream/master..master` is therefore the complete list of what Lake.Parquet adds.
- **The stack is rebaselined deliberately.** Moving onto a newer upstream is a choice the maintainer
  makes, because upstream's changes can break the changes on top: `lake-stack rebaseline` rebases the
  stack, folds in fixups, checks it and runs the whole test suite locally, then stages it on a
  `staging/<name>` branch (`staging/v0.1.1`) for CI to build as it builds `main`. Only once that
  build is green does `--push` promote it to `main`. A change upstream has taken drops out of the stack by itself, and the report says so.
  Nothing rebases on a schedule.
- **Nothing is lost when `main` moves.** Before a rebaseline is published the previous head is tagged
  `lake/stack/<date>-<sha>`, and every release is tagged `lake-v<version>`, so a pinned commit stays
  reachable.

Every change also exists as a branch `lake/change/NNNN-name`: upstream plus that change (and only
the changes it depends on), rebuilt at every rebaseline. Its diff against upstream is exactly what an
upstream pull request would contain.

[Lake.NET's `docs/lake-parquet/maintaining.md`](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/maintaining.md) is the guide to this structure: every ref and what
moves it, how to rebaseline onto upstream, re-basing other branches onto a new stack with one command
(the `rewire` command of [`eng/lake/Lake.Stack`](../eng/lake/Lake.Stack), the C# tool that runs
the whole process), and resolving a rebase that stops.
[Lake.NET's `docs/lake-parquet/changes.md`](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/changes.md) has the rules for changes and their records.
