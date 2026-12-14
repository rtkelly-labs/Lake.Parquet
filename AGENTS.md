# AGENTS.md

This is the Lake.Parquet fork of Parquet.Net (aloneguid/parquet-dotnet). Almost all of `src/` is upstream's code.
`main` is upstream's history, unchanged, plus a stack of commits on top: `lake(lake_parquet_packaging)` (packaging,
tooling) and one `lake(<slug>)` commit per change, kept by [Oxbow](https://github.com/rtkelly-labs/oxbow). Upstream's
repository is gone: its last commit is the branch `original-master`, which the stack sits on.

## Where decisions live

**Every major decision about this fork is made in Lake.NET, not here.** Read these before changing anything beyond a
single change's code and record:

| Question | Lake.NET page |
|---|---|
| What has been decided, and why; how changes are written | [docs/lake-parquet/decisions.md](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/decisions.md) |
| Why the fork exists, what belongs in it | [docs/lake-parquet/vision.md](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/vision.md) |
| The stack's rules, the record format | [docs/lake-parquet/changes.md](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/changes.md) |
| Refs, rebaselining, staging, history, recovering | [docs/lake-parquet/maintaining.md](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/maintaining.md) |
| Test layers, verification, benchmarks, profiling | [docs/lake-parquet/testing.md](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/testing.md) |
| Proposing a change upstream (by hand only) | [docs/lake-parquet/upstreaming.md](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/upstreaming.md) |

If a task needs a decision those pages do not make (a new rule, a new kind of change, a change to the process or to
what the package contains), stop and propose it as a Lake.NET pull request; the code here follows once it is decided.
Do not add design or process documents to this repository.

**The one document written here is a change's record**, `changes/<slug>.md`, in the same commit (and pull
request) as the change's code: what it does, why, its evidence, its compatibility, its upstream status.

## Writing a change so it can be rewritten deterministically

Every change is replayed whenever the stack is folded or reordered, and sometimes has to be re-made. Write it so
that can be done mechanically:

- Make the smallest edit that does the job, in upstream's style. Do not reformat, rename or restructure upstream
  code: every line touched is a line that can conflict.
- Write the record so the change could be re-implemented from it alone: the problem, the exact behaviour changed,
  and the evidence (the test that fails without it, or BenchmarkDotNet numbers against upstream).
- Do mechanical edits with tools driven by data, never by hand: the namespace rename (`eng/lake/RenameNamespace.cs`),
  files left out of the package (`eng/lake/Lake.Parquet.targets`), members left out (`eng/lake/strip-members.json`,
  each with a syntax hash; refresh with `dotnet run eng/lake/StripMembers.cs -- . eng/lake/strip-members.json --hashes`
  only after checking the member is still unneeded).
- Change generated code in its template (`*.tt`) and the generated file together, identically.
- When a replay conflicts, re-make the change from its record on the new code and prove it again
  (`oxbow verify --change <slug>`); do not merge hunks until it compiles.

## Rules

- One change is one commit, `lake(<slug>): title`, containing its record `changes/<slug>.md`. The slug is three
  lower-case words joined by `_`, and never changes. A fix to an existing change is a `fixup! lake(<slug>): title`
  commit, folded in by `oxbow fold`. Never add a merge commit above upstream.
- The stack's order is derived, not chosen: from each record's `depends_on`, then its `group`, then its slug. A
  change that needs another's code names it in `depends_on`; `oxbow order` puts the stack in that order.
- Never rewrite upstream's commits (`original-master` and below) or a published `main`; never delete tags or
  `lake/history/*` and `lake/change/*` refs, which are the stack as Lake.Stack published it. Rewriting the stack
  (`oxbow fold`, `oxbow order`) is the maintainer's decision: never push one unless asked to. A rewritten stack
  reaches `main` only through `staging/<name>` with `lake-ci` green.
- Commit subjects and PR titles follow `commitlint.config.mjs`. Release notes come from them through git-cliff.
- The process is Oxbow's. Change it there (rtkelly-labs/oxbow), not here; `lake.yml` pins the commit it runs.
- Source keeps the `Parquet` namespace. `Lake.Parquet` exists only in the CI build.
- Performance claims need BenchmarkDotNet numbers (`eng/lake/Lake.Parquet.Benchmarks`) against upstream, in the record.
- Upstream does not accept AI-generated issues or PRs and blocks accounts that send them. Never open an issue, PR or
  comment on aloneguid/parquet-dotnet. Prepare material for a person instead.

## Commands

.NET via `dotnet` (SDKs 8 and 10). Python with `pyarrow` and `pandas` for the Arrow interop tests.

```bash
# oxbow: a checkout of rtkelly-labs/oxbow at the commit lake.yml pins (OXBOW_REF)
alias oxbow='dotnet run --project ../oxbow/src/Oxbow --configuration Release --'
STACK='--upstream origin/original-master --prefix lake'
oxbow check $STACK                           # the stack follows the rules
oxbow status $STACK                          # the changes and their status
oxbow check-pr --prefix lake --title 'lake(some_new_change): Title' --base origin/main   # a pull request
oxbow verify $STACK --change bss_int16_columns --tests src/Parquet.Test -- \
  dotnet test src/Parquet.Test/Parquet.Test.csproj -c Release   # one change alone: passes, and fails without its code
oxbow fold --onto origin/original-master --merge eng/lake/strip-members.json=keyed-lines:values=sha256   # fold fixups
oxbow order $STACK                           # put the changes in the derived order
dotnet test src/Parquet.Test/Parquet.Test.csproj
dotnet test eng/lake/Lake.Parquet.Conformance           # against parquet-cpp, both directions
cd eng/lake/Lake.Parquet.Benchmarks && dotnet run -c Release -- --filter '*'   # BenchmarkDotNet
```

The Lake.Parquet build, as CI runs it, on a copy:

```bash
cp -r . /tmp/lake && rm -rf /tmp/lake/.git
dotnet run eng/lake/StripMembers.cs -- /tmp/lake eng/lake/strip-members.json
dotnet run eng/lake/RenameNamespace.cs -- /tmp/lake/src Parquet Lake.Parquet
T="$PWD/eng/lake/Lake.Parquet.targets"
dotnet build /tmp/lake/src/Parquet/Parquet.csproj -c Release \
  -p:CustomBeforeMicrosoftCommonTargets="$T" -p:CustomBeforeMicrosoftCommonCrossTargetingTargets="$T"
dotnet run eng/lake/VerifyLakeAssembly.cs -- /tmp/lake/src/Parquet/bin/Release/net10.0/Lake.Parquet.dll
```
