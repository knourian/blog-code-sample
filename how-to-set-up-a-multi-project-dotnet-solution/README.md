# A multi-project .NET solution

This sample is a small Markdown table-of-contents generator. It exists to show how four projects fit together and how they share build settings. It needs the .NET 10 SDK.

| Project            | What it does                                                                   |
| ------------------ | ------------------------------------------------------------------------------ |
| `src/Core`         | Turns Markdown headings into a nested list of links. Uses Markdig for parsing. |
| `src/Cli`          | Reads a Markdown file and prints the list.                                     |
| `src/WebApp`       | Accepts Markdown in a POST body and returns the list.                          |
| `tests/Core.Tests` | Tests the parser. This is the only project that uses xUnit.                    |

`Cli` and `WebApp` both reference `Core`, and neither references the other. `Core` references neither application.

## Run it

From this directory:

```bash
dotnet build
dotnet test --no-build
dotnet run --no-build --project src/Cli -- example.md
```

The CLI prints:

```markdown
- [Guide](#guide)
  - [Install](#install)
  - [Install](#install-1)
- [Next](#next)
```

It only reads `example.md`. A missing argument or a bad path prints to stderr and exits nonzero.

To try the API, start it in one terminal:

```bash
dotnet run --no-build --project src/WebApp -- --urls http://127.0.0.1:5080
```

Then send the same file from another terminal:

```bash
curl --fail -sS -H 'Content-Type: text/markdown' --data-binary @example.md \
  http://127.0.0.1:5080/toc > src/WebApp/obj/http.md
dotnet run --no-build --project src/Cli -- example.md | diff -u src/WebApp/obj/http.md -
```

No diff means both entry points returned the same bytes. Send raw UTF-8 Markdown, not JSON. Input without headings returns an empty body.

## Shared build settings

`Directory.Build.props` holds the settings every project should share: the target framework, nullable reference types, implicit usings, the C# version, warnings as errors, and the analyzer setup. `Directory.Packages.props` holds the NuGet versions.

MSBuild finds both files by walking up from each **project directory**, not from `Toc.slnx`. The test project has its own files under `tests/`, and each one imports the root file so the test settings add to the root settings instead of hiding them. To see what a project actually evaluates:

```bash
dotnet msbuild src/Core/Core.csproj -getProperty:DirectoryBuildPropsPath,Nullable
dotnet msbuild tests/Core.Tests/Core.Tests.csproj -getProperty:DirectoryBuildPropsPath,IsPackable
```

The second command should point at `tests/Directory.Build.props` and report `IsPackable=false`. Remember that MSBuild filenames are case-sensitive on Linux, so `directory.build.props` is a different file.

`Directory.Build.props` is imported early, which means a project file can override its defaults later. `Directory.Build.targets` is imported after the project body, so it's the place for checks that need the final values.

## Package versions

Each project declares the packages it uses. The central file owns the versions. Markdig is declared only by `Core`, the test packages only by `Core.Tests`, and the four analyzers in the root props because every project should run them.

`packages-before.tsv` records the dependency graph from before the versions were centralized. To compare it with the current graph, run this from the sample directory (it needs `jq`):

```bash
set -o pipefail
dotnet list Toc.slnx package --include-transitive --format json \
  | jq -r -f package-graph.jq | LC_ALL=C sort | diff -u packages-before.tsv -
```

No output and exit code 0 means no resolved package version changed.

## Analyzers

All four projects reference `SonarAnalyzer.CSharp`, `Roslynator.Analyzers`, `Meziantou.Analyzer`, and `Microsoft.CodeAnalysis.BannedApiAnalyzers` in both Debug and Release. `PrivateAssets="all"` keeps them out of anything that consumes the library.

The banned-API analyzer reads its list from `BannedSymbols.txt`, which forbids `System.Environment.Exit(int)`. `.editorconfig` turns that diagnostic, RS0030, into a build error. To check it, put `Environment.Exit(1);` before the usage message in `src/Cli/Program.cs` and build both configurations:

```bash
dotnet build -c Debug
dotnet build -c Release
```

Both should fail with RS0030. Remove the line and build again.

For the IDE0022 rule, add `private static int Probe() => 1;` inside `Toc` in `src/Core/Toc.cs`. `dotnet build` should fail. Change it to `private static int Probe() { return 1; }`, rebuild, then remove the probe. The test project is exempt from this rule, so its expression-bodied test still builds.

## Limits

`Core` uses Markdig's GitHub-style identifiers; it doesn't re-implement GitHub's slug algorithm. Custom HTML anchors and GitHub extensions that change rendering are out of scope. Each heading nests under the nearest earlier heading of lower rank, so skipping a level never leaves an empty list level.
