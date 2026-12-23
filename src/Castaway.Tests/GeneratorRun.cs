using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Castaway.Tests;

/// <summary>What one generator run produced.</summary>
internal sealed record GeneratorRun(
    GeneratorDriverRunResult Result,
    Compilation Output,
    ImmutableArray<Diagnostic> GeneratorDiagnostics,
    ImmutableArray<Diagnostic> CompileDiagnostics)
{
    /// <summary>The text of every generated file except the attributes.</summary>
    public string MappingText => string.Join(
        "\n// ----\n",
        Result.Results.SelectMany(r => r.GeneratedSources)
            .Where(s => s.HintName != "Castaway.Attributes.g.cs")
            .OrderBy(s => s.HintName, StringComparer.Ordinal)
            .Select(s => s.SourceText.ToString()));
}
