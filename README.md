[![AI Assisted](https://img.shields.io/badge/development-AI%20assisted-792ee5.svg?logo=openai&logoColor=white)](AI_POLICY.md)

# Lake.Parquet

**Lake.Parquet is a fork of [Parquet.Net](https://github.com/aloneguid/parquet-dotnet)**, the fully
managed Apache Parquet library by Ivan Gavryliuk ([@aloneguid](https://github.com/aloneguid)) and its
contributors. Almost all of the code here is theirs. This fork is upstream's history, unchanged, with a
short stack of recorded changes on top, rebaselined onto a newer upstream when the maintainer decides to. It publishes the result
to NuGet as [`Lake.Parquet`](https://www.nuget.org/packages/Lake.Parquet), in the `Lake.Parquet`
namespace.

If you do not need one of the changes listed in [`docs/changes/`](docs/changes/), use
[Parquet.Net](https://www.nuget.org/packages/Parquet.Net). It is the original and the better-supported
choice.

## Attribution and licence

Parquet.Net is MIT licensed. [`LICENSE`](LICENSE) is upstream's, with upstream's
copyright and a second line for the fork's changes, and it ships inside the `Lake.Parquet` package. The package's authors field credits
upstream first. Upstream's own documentation is in [`docs/README.md`](docs/README.md) and applies to
Lake.Parquet unchanged apart from the namespace.

## What the fork is for

[Lake.NET](https://github.com/rtkelly-labs/Lake.NET) (Apache Iceberg and DuckLake for .NET) needs a
fully managed Parquet library, and upstream Parquet.Net cannot yet write or read what Iceberg requires.
The changes it carries fall into three groups:

- **Iceberg needs**: field IDs on every field, read back from files (Iceberg resolves columns by ID,
  so nested columns are impossible without them); physical values (lossless `timestamp_ns`, unscaled
  decimals); `fixed[n]`; Parquet modular encryption; typed statistics in each type's sort order; the
  legacy list shapes the Iceberg spec requires readers to accept.
- **Bugs found on the way** that make other engines read Parquet.Net's files wrongly: timestamp
  statistics in the wrong unit (DuckDB prunes away matching rows), UUID statistics in the wrong byte
  order, `List<T?>` losing nulls, `DATA_PAGE_V2` with repetition levels, and more.
- **Performance**: Zstd decompression without double copies, and byte-array and text values decoded
  into one array per page (reads of string and UUID columns about twice as fast). Found by Lake.NET's
  backend benchmark against ParquetSharp and by
  [Parquet.SourceGenerator](https://github.com/rtkelly-labs/Parquet.SourceGenerator)'s cross-library
  benchmarks, whose open items come here as changes once they are made and measured.

Each change is:

- **Evaluated against upstream**: tested or benchmarked against the same code without it.
- **Recorded** in [`docs/changes/`](docs/changes/), with whether it has gone upstream.
- **Retired** once upstream has it or an equivalent, whoever raised it there.

The aim is for the list to shrink, not grow. The fork's decisions and process are documented in Lake.NET, under
[`docs/lake-parquet/`](https://github.com/rtkelly-labs/Lake.NET/tree/main/docs/lake-parquet), starting with its [decisions](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/decisions.md);
this repository carries the code and one record per change. [Lake.NET's `docs/lake-parquet/vision.md`](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/vision.md) has the reasoning
and the boundaries.

## Using it

```bash
dotnet add package Lake.Parquet
```

```csharp
using Lake.Parquet;
using Lake.Parquet.Serialization;
```

The API is upstream's plus the recorded changes, minus the reflection-based serializer (below). Code
written against Parquet.Net's reader, writer and schema moves across by changing `Parquet` to
`Lake.Parquet` in its `using` directives. `Lake.Parquet.Serialization` keeps only the attribute types,
which [Parquet.SourceGenerator](https://github.com/rtkelly-labs/Parquet.SourceGenerator) recognises. The assembly is `Lake.Parquet.dll`, so
both packages can be referenced side by side, for example to compare them.

Versions follow their own semver, starting at 0.1.0. Each release is a tag, `lake-v<version>`, and
its notes name the upstream commit it is based on.

## How the history is kept

`main` is upstream's history, unchanged, with one `lake(NNNN)` commit per change on top. [docs/lake-history.md](docs/lake-history.md) covers rebaselines and tags.

## How it is tested

Beyond upstream's suite and each change's own tests, a conformance harness generates random schemas, values and
writer options and checks every file against parquet-cpp in both directions (what the library writes, and what
parquet-cpp writes for the library to read), statistics and encryption included; and `lake-stack verify` proves
each change alone on upstream. [Lake.NET's `docs/lake-parquet/testing.md`](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/testing.md) has every layer and how to run it.

## How Lake.Parquet is built

CI renames a throwaway copy to `Lake.Parquet`, leaves the serializer out and runs upstream's tests on it; the tree stays upstream's so rebases do not conflict. [docs/lake-build.md](docs/lake-build.md) has each step.

## Contributing

- A new change is a pull request whose squash commit is titled `lake(NNNN): title` and that adds its
  record `docs/changes/NNNN-name.md` ([format](https://github.com/rtkelly-labs/Lake.NET/blob/main/docs/lake-parquet/changes.md)).
- A fix to an existing change is a pull request titled `fixup! lake(NNNN): title`; the next rebaseline
  folds it into that change's commit.
- Prefer upstream. If a change is useful to everyone, it belongs in Parquet.Net; the record links the
  upstream issue or PR.
- **Upstream does not accept AI-generated issues or pull requests**, and blocks accounts that send
  them. Work on this fork can be AI-assisted (see [`AI_POLICY.md`](AI_POLICY.md)). Anything raised
  upstream has to be written by a person.

---

## 🤖 AI Utilization & Transparency

This project leverages AI-assisted software engineering and agentic workflows for rapid development, test scaffolding, and documentation.

* **Human Accountability:** The maintainer reviews all architecture, code changes, and pull requests, assuming 100% responsibility for the correctness, stability, and security of all merged code.
* **Automated Verification:** All features and contributions are validated by automated test suites (.NET 8 & .NET 10), strict type checking, and automated CI pipelines.
* **Community Policy:** For contributor guidelines regarding generative AI tooling, see [**`AI_POLICY.md`**](AI_POLICY.md).
