# Contributing

Thanks for helping. Issues and pull requests are welcome.

## Build and test

You need the .NET 10 SDK.

```sh
scripts/check.sh              # build + all tests
scripts/check.sh --coverage   # also measures line coverage of src/Castaway (at least 90%)
dotnet run --project src/Castaway.Sample
```

## How the generator works

```
src/Castaway/
  MapperGenerator.cs     the pipeline: find [MapsTo] classes and [assembly: MapsTo] files, read each type into a model,
                         then write code and report problems
  AttributeSource.cs     the attributes, written into each project that uses the package
  Diagnostics.cs         every CAST diagnostic
  Model/                 equatable records passed between pipeline steps (no symbols, so steps cache)
  Parsing/               symbols to models: MappingParser reads a class, AssemblyMappingParser the assembly attributes in
                         a file, PropertyLinker pairs properties, MemberClassifier decides how each is filled,
                         Unflattener rebuilds the objects flattening reads on the way back, PairRules applies what
                         [MapsTo] says about one mapping (Ignore, Inputs, Direction)
  Emit/                  models to code: MappingEmitter writes a class, CollectionHelpers writes the item loops,
                         UpdateWriter updates nested objects in place, ProjectionWriter writes IQueryable
                         projections, SharedWriter writes the private methods of a PreserveReferences mapping,
                         MappingChecks reports what the code leaves out
src/Castaway.CodeFixes/  quick fixes for the diagnostics, in an assembly of their own because they need Roslyn's
                         Workspaces, which the compiler doesn't load. Castaway.csproj packs it next to the generator.
                         A diagnostic that needs more than its location for a fix carries a FixHint in its properties.
```

Reading happens once per type: a class with `[MapsTo]` also takes the `[assembly: MapsTo]` attributes that map from
it, and any other type is read in the file with its first assembly attribute. Each model then feeds two outputs:

- **Code.** The model without source locations (`MappingModel.ForEmit`), plus only the methods it calls from other
  mappings, and the ones those call in turn, which projections write inline (`MethodTable.Slice` of the table every
  model contributes to). Adding a line above a class, or changing
  a mapping this one doesn't call, leaves the input equal, so the file isn't written again.
- **Diagnostics.** The model with locations, checked by `MappingChecks`. This reruns when lines move, but it's
  cheap and writes no code.

Both outputs decide which methods exist through `PlannedMethod.For`, so they can't disagree.

## Tests

- `OutputTests` compare the generated code for each feature with `src/Castaway.Tests/Expected/`. After an
  intended change, run `CASTAWAY_UPDATE_EXPECTED=1 scripts/check.sh` and review the diff.
- `BehaviourTests` compile each feature, load it and run its round trip (`Check.Run()` in `Sources.cs`).
- `DiagnosticTests` cover every diagnostic's id, location and message.
- `CodeFixTests` and `CodeFixEditTests` apply each quick fix in a workspace that runs the generator, compare the
  code it writes, and check the generator has nothing left to report.
- `CachingTests` check that unrelated edits leave the pipeline cached.

## Benchmarks

```sh
dotnet run -c Release --project src/Castaway.Benchmarks -- --filter '*'
```

Before timing anything, the benchmarks check that every mapper gives the same result. Run them before and after a
change to the generated code, and update the table in the README when the numbers move.

## Style

One type per file, files under 400 lines, no partial classes, no warnings. Names are short and say what they mean.
Messages are plain sentences that say what to do next. Pull request titles follow Conventional Commits
(`feat:`, `fix:`, `docs:`...), because they choose the next version (see [Releases](#releases)).

## Checks on pull requests

The **CI** workflow runs `scripts/check.sh --coverage` (no warnings, every test, at least 90% line coverage of
`src/Castaway`), packs Castaway and runs `.github/scripts/check-package.sh` on the package. That script checks the generator
is under `analyzers/dotnet/cs` with no dependencies, then installs the `.nupkg` into a new project and maps an object
both ways. Run it yourself after changing the `.csproj`:

```sh
dotnet pack src/Castaway -c Release -o artifacts/package
.github/scripts/check-package.sh artifacts/package/Castaway.0.0.0-dev.nupkg
```

The **PR title** workflow checks the title is a Conventional Commit.

## Releases

Every merge to `main` can release. Pull requests are squash merged, and the title becomes the commit message, so a
title must be a [Conventional Commit](https://www.conventionalcommits.org); the **PR title** check says how when one
isn't. The release workflow reads the messages since the last tag and picks the version:

| Title starts with | Release |
|---|---|
| `fix:`, `perf:` (`fix(emit): ...` with a scope) | patch, 1.4.2 → 1.4.3 |
| `feat:` | minor, 1.4.2 → 1.5.0 |
| `feat!:` or any type with `!`, or a `BREAKING CHANGE:` line in the description | major, 1.4.2 → 2.0.0 (0.2.0 → 1.0.0) |
| `docs:`, `test:`, `refactor:`, `build:`, `ci:`, `chore:`, `style:`, `revert:` | none; they ship with the next release |

The version exists only there. The `.csproj` says `0.0.0-dev`, so a local pack is never mistaken for a release, and
the expected files in `src/Castaway.Tests/Expected/` show `{version}` where the generator stamps its own.

`.github/scripts/next-version.sh` prints what the next release would be. The workflow builds and tests everything,
packs Castaway with that version and checks the package, then publishes it to NuGet and makes an immutable GitHub
release with the `.nupkg` and notes made from the pull request titles. A published release and its tag can never
change, and neither can a NuGet version, so a mistake is fixed by a new release. If a check fails, nothing is
published and the next merge tries that version again.

Before a release that adds diagnostics, move their rows from `AnalyzerReleases.Unshipped.md` to
`AnalyzerReleases.Shipped.md` under the new version.

Dependabot opens weekly updates, with minor and patch updates grouped into one pull request per ecosystem. Those turn
on auto-merge and merge when **CI** and **PR title** pass. None of them release by themselves (`build(deps):` and
`ci(deps):`): nothing they update is in the package. Major updates wait for a person. `Microsoft.CodeAnalysis.CSharp`
is never updated, because the generator is built against the oldest Roslyn it supports.

One-time setup on GitHub and NuGet:

1. **Settings → General**: under **Pull Requests**, allow only **squash merging**, with **Default commit message**
   set to **Pull request title and description**; tick **Allow auto-merge** and **Automatically delete head
   branches**. Under **Releases**, tick **Enable release immutability**.
2. **Settings → Rules → Rulesets → New branch ruleset** for the default branch: **Restrict deletions**, **Block force
   pushes**, **Require a pull request before merging** (0 approvals, so Dependabot's updates can merge) and **Require
   status checks to pass** with `checks` and `title`.
3. A fine-grained personal access token with access to this repository and **Contents** and **Pull requests**
   read and write, saved under **Settings → Secrets and variables → Dependabot** as `AUTOMERGE_TOKEN`. A merge made
   with the workflow's own token wouldn't start the release workflow.
4. On [nuget.org](https://www.nuget.org), under your account's **Trusted Publishing**, add a policy for the owner
   `FreeReins`, the repository `Castaway` and the workflow file `release.yml`. Then save the nuget.org user name
   (not the email address) under **Settings → Secrets and variables → Actions** as `NUGET_USER`. The workflow
   trades its GitHub identity for an API key that lasts an hour, so no NuGet key is stored anywhere.
