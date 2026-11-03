---
title: "Seven analyzer rules that find bugs fail the Lake build"
kind: addition
status: fork-only
depends_on: [0048, 0089, 0090, 0091]
---

# 0092 Seven analyzer rules that find bugs fail the Lake build

## What and why

Lake.NET decision 12: the Lake build gates the analyzer rules that find bugs, not style, using the .NET SDK's own
analyzers.

- `eng/lake/Lake.Parquet.globalconfig` raises seven rules to warnings. The project treats warnings as errors, so each
  fails the build:

  | Rule | Finds |
  |---|---|
  | CA1849 | a blocking call, such as `Stream.Flush()`, in an async method |
  | CA2016 | a `CancellationToken` not passed on |
  | CA2012 | a `ValueTask` awaited twice, or not consumed |
  | CA2208 | an argument exception whose parameter name is not a parameter |
  | CA1305 | formatting or parsing with the current culture |
  | CA1309 | a string comparison that is not ordinal |
  | CA1310 | a string comparison that uses the current culture |

  The SDK's default mode already raises 28 rules of this kind (CA2013, CA2200, CA2247, CA2259 and others), and the
  build already gates them. They are not repeated.
- `Lake.Parquet.targets` adds the file as an `EditorConfigFiles` item for the library, under the same condition as
  `IsAotCompatible`. It is a global config (`is_global`, `global_level = 100`), so it overrides any `.editorconfig`
  severity for these rules. Upstream's build never sees it, and no upstream file changes.
- `lake.yml` gains a canary beside the AOT one. It adds a file with one finding for each rule to a copy of the renamed
  source, and requires the build to fail with all seven.

## Evaluation

- **Packages evaluated:** each was run on the stripped, renamed library (net10.0), and only findings beyond the SDK's
  default ones were counted.

  | Package | Licence | Extra findings | Bugs among them |
  |---|---|---|---|
  | .NET SDK analyzers, every rule (`AnalysisMode=All`) | MIT | 288 | the ten below. The rest are style: CA2007 alone is 102 |
  | Meziantou.Analyzer 3.0.320 | MIT | 642 | the same ones (MA0040 duplicates CA2016, MA0015 duplicates CA2208). The rest are style: MA0004, MA0048, MA0051 |
  | Roslynator.Analyzers 5.0.1 | Apache-2.0 | 5,357 | none: whitespace, documentation and layout |
  | Microsoft.VisualStudio.Threading.Analyzers 18.12.1 | MIT | 19 | the blocking flush (VSTHRD103, the same finding as CA1849). 17 are VSTHRD200, the Async suffix |
  | AsyncFixer 2.1.0 | Apache-2.0 | 4 | the blocking flush (AsyncFixer02) |
  | IDisposableAnalyzers 4.0.8 | MIT | 11 | none: ownership the library handles on purpose |
  | ErrorProne.NET.CoreAnalyzers 0.9.0-beta.4 | MIT | 11 | none. Only pre-release builds exist |
  | SonarAnalyzer.CSharp 10.35 | SONAR Source-Available License 1.0 | not used | not open source |

  No third-party package found a bug the SDK's rules did not, so the gate adds no dependency.
- **The gate's findings before `lake(0089)`–`lake(0091)`:** ten, all fixed:
  - CA1849, a synchronous `Stream.Flush()` per page in the async write path. It throws on ASP.NET Core's response body
    (`lake(0089)`).
  - CA2016 (2): tokens not passed to the page header and footer copies (`lake(0089)`).
  - CA2208 (5): three message strings passed as the parameter name, and an unencodable maximum reported as the minimum
    (`lake(0090)`).
  - CA1305 (2): `BigDecimal.ToString()` signs a scale-0 value in the current culture's minus (`lake(0091)`).

  CA2012, CA1309 and CA1310 have no findings; they guard against regressions.
- **Rules evaluated and left out:**
  - CA1307: its two findings are `string.GetHashCode()`, which is already ordinal.
  - CA1508 (dead conditional code): one finding, a branch of `SchemaEncoder.GetSystemType` that an earlier return
    makes unreachable. That is dead code, not a bug, and the rule's data-flow analysis is known for false positives.
  - IDE0059 (an unused assignment): 12 findings, none a bug, 8 of them in the generated `Meta/Parquet.cs`.
  - IDE0060 (an unused parameter): 21 findings. Seven are methods that take a `CancellationToken` and ignore it,
    fixed on their own (`lake(0093)`). The other 14 are unused on purpose, and gating would need a suppression in upstream
    code for each.
  - Both IDE rules run only with `EnforceCodeStyleInBuild`, which also turns on upstream's style rules: 2,376
    parenthesis findings in the generated `BitPackedEncoder.cs` alone.
- **The Lake build** (net8.0 and net10.0) passes with the gate on.
- **The canary** fails the build with CA1305, CA1309, CA1310, CA1849, CA2012, CA2016 and CA2208.

## Upstream

Not applicable: this is the fork's build. The fixes it led to (`lake(0089)`–`lake(0091)`) can each be proposed.

## Compatibility

None: the package's code and API are unchanged.
