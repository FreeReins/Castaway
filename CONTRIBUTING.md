# Contributing

Thanks for helping. Issues and pull requests are welcome.

## Build and test

You need the .NET 10 SDK.

```sh
scripts/check.sh              # build + all tests
scripts/check.sh --coverage   # also measures line coverage of src/ (at least 90%)
dotnet run --project samples/Castaway.Sample
```

## How the generator works

```
src/Castaway/
  MapperGenerator.cs     the pipeline: find [MapsTo] classes, read each into a model, combine, write
  AttributeSource.cs     the attributes, written into each project that uses the package
  Diagnostics.cs         every CAST diagnostic
  Model/                 equatable records passed between pipeline steps (no symbols, so steps cache)
  Parsing/               symbols to models: PropertyLinker pairs properties, MemberClassifier decides how each is filled
  Emit/                  models to code: MappingEmitter writes a class, CollectionHelpers writes the item loops
```

Reading happens once per class with `[MapsTo]`. Writing needs every model, because a nested property calls the
method generated for its own type; `MethodTable` finds it.

## Tests

- `OutputTests` compare the generated code for each feature with `tests/Castaway.Tests/Expected/`. After an
  intended change, run `CASTAWAY_UPDATE_EXPECTED=1 scripts/check.sh` and review the diff.
- `BehaviourTests` compile each feature, load it and run its round trip (`Check.Run()` in `Sources.cs`).
- `DiagnosticTests` cover every diagnostic's id, location and message.
- `CachingTests` check that unrelated edits leave the pipeline cached.

## Benchmarks

```sh
dotnet run -c Release --project benchmarks/Castaway.Benchmarks -- --filter '*'
```

Before timing anything, the benchmarks check that every mapper gives the same result. Run them before and after a
change to the generated code, and update the table in the README when the numbers move.

## Style

One type per file, files under 400 lines, no partial classes, no warnings. Names are short and say what they mean.
Messages are plain sentences that say what to do next. Commit messages follow Conventional Commits
(`feat:`, `fix:`, `docs:`...).
