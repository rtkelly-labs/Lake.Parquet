# How Lake.Parquet is built


The source keeps upstream's namespaces, project names and files: renaming them in the tree would
make every upstream rebase conflict across hundreds of files. The rename happens in CI
([`.github/workflows/lake.yml`](../.github/workflows/lake.yml)), on a throwaway copy:

1. [`eng/lake/RenameNamespace.cs`](../eng/lake/RenameNamespace.cs) rewrites namespace declarations,
   `using` directives and `global::` names from `Parquet` to `Lake.Parquet`, as syntax rather than
   text, and fails if any survive.
2. [`eng/lake/Lake.Parquet.targets`](../eng/lake/Lake.Parquet.targets) is injected into the build
   through MSBuild's `CustomBefore…` hooks. It sets the assembly name, package id, version and
   metadata, and the package README, and leaves the serializer out (below), without editing
   upstream's project file.
3. [`eng/lake/VerifyLakeAssembly.cs`](../eng/lake/VerifyLakeAssembly.cs) reads the built assemblies'
   metadata and fails if any namespace is not under `Lake.Parquet`, if any serializer type is in
   them, or if a serialization attribute is missing.
4. Upstream's own test suite, with every change's tests, runs against the renamed build (less the
   serializer's tests), and then the package is packed and its contents checked. The `suite` job runs
   the whole suite, serializer included, on the plain build.

### What Lake.Parquet leaves out

Upstream's `ParquetSerializer` maps classes to columns at run time with reflection and compiled
expression trees: `Serialization/ParquetSerializer.cs`, `Serialization/ParquetClrSchemaExtensions.cs`,
`Serialization/Dremel/` and `Extensions/ExpressionExtensions.cs`, about 2,600 lines. Parquet.SourceGenerator
does the same at compile time, and neither it nor Lake.NET calls the serializer, so the Lake build does
not compile those files, nor `Utils/FileMerger.cs`, which only they and its own test used. They stay in
the tree as upstream wrote them, so a rebaseline never conflicts on them. [`eng/lake/Strip/`](../eng/lake/Strip/)
holds the one method the rest of the library used from them. The attribute types in
`Serialization/Attributes/` stay.

Members that only that code used are left out too, by [`eng/lake/StripMembers.cs`](../eng/lake/StripMembers.cs)
on the CI copy before the rename: the untyped `ReadRawColumnDataBaseAsync` and the writer's
`RawColumnData` overloads, `MapField.CreateSimpleDictionary`, and five CLR type helpers. Each is named in
[`eng/lake/strip-members.json`](../eng/lake/strip-members.json) with a hash of its syntax, so when upstream
edits, renames or removes one the build fails and says which, rather than removing something new
unseen (`dotnet run eng/lake/StripMembers.cs -- . eng/lake/strip-members.json --hashes` prints the
current hashes).

With those gone, the trimming and AOT analyzers (`-p:IsAotCompatible=true`) report 3 findings, where
they reported 76: the CLR type helpers `DataField` uses when it is built from a type.
`-p:LakeKeepSerializer=true` builds the package with the serializer, to compare.

Upstream's `build.yml` stays as upstream wrote it. `lake-ci` is the fork's own required check.
