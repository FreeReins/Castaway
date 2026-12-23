# AGENTS.md

Castaway is a C# source generator that writes object-mapping code at compile time. Read [README.md](README.md) for
what it does and [CONTRIBUTING.md](.github/CONTRIBUTING.md) for how the code is laid out.

## Check your work

```sh
scripts/check.sh                 # build + all tests: one line when clean, only the problems otherwise
scripts/check.sh OutputTests     # build + one test class
scripts/check.sh --build         # build only
scripts/check.sh --coverage      # build + tests + line coverage of src/Castaway (must be at least 90%)
```

A change is done when the build has no warnings and the tests pass. After changing what the generator writes, run
`CASTAWAY_UPDATE_EXPECTED=1 scripts/check.sh`, then read the diff of `src/Castaway.Tests/Expected/` before
keeping it.

## Rules the code doesn't make obvious

- Never commit or push. The owner does that.
- Never write a version number in the `.csproj`, README or expected files. The release workflow chooses it from
  the pull request titles (CONTRIBUTING.md, Releases).
- The generator targets netstandard2.0 and Roslyn 4.8.0. Don't use APIs newer than that.
- The code it writes must compile with C# 7.3 on netstandard2.0: no `#nullable` unless the language version allows
  it, no collection expressions, no newer syntax. `OutputTests` checks this.
- Pipeline models hold only equatable values (records, strings, `EquatableArray<T>`), never symbols or syntax.
  `CachingTests` checks this.
- One type per file, files under 400 lines, no partial classes.
- Every diagnostic message says what's wrong and what to do, in plain sentences. A new diagnostic also goes in
  `AnalyzerReleases.Unshipped.md`, the README table and `DiagnosticTests`.
- After a change to the code the generator writes, run the benchmarks (see README) and compare with the README table.
