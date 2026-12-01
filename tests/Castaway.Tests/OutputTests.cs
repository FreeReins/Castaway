using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary>Compares what the generator writes for each feature with the files in Expected/.</summary>
public class OutputTests
{
    [Test]
    [Arguments(nameof(Sources.SameNames))]
    [Arguments(nameof(Sources.Names))]
    [Arguments(nameof(Sources.Collections))]
    [Arguments(nameof(Sources.Nested))]
    [Arguments(nameof(Sources.Attributes))]
    [Arguments(nameof(Sources.Shapes))]
    public async Task Writes_the_expected_code(string name)
    {
        var source = (string)typeof(Sources).GetField(name)!.GetValue(null)!;
        await Matches(name, GeneratorHarness.Run(source));
    }

    [Test]
    public async Task Writes_csharp_7_3_without_nullable_for_old_language_versions()
    {
        var run = GeneratorHarness.Run(Sources.Legacy, LanguageVersion.CSharp7_3);
        await Assert.That(run.MappingText).DoesNotContain("#nullable");
        await Matches("Legacy", run);
    }

    [Test]
    public async Task Compiles_for_netstandard2_0_with_csharp_7_3()
    {
        var run = GeneratorHarness.Run(Sources.Legacy, LanguageVersion.CSharp7_3, netStandard: true);
        await Assert.That(run.MappingText).DoesNotContain("CollectionsMarshal");
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    public async Task Writes_the_attributes_without_newer_syntax()
    {
        var run = GeneratorHarness.Run("namespace Empty { }", LanguageVersion.CSharp7_3, netStandard: true);
        var attributes = run.Result.Results[0].GeneratedSources.Single(s => s.HintName == "Castaway.Attributes.g.cs");
        await Assert.That(attributes.SourceText.ToString()).Contains("#if !CASTAWAY_NO_ATTRIBUTES");
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    private static async Task Matches(string name, GeneratorRun run)
    {
        await Assert.That(string.Join("\n", run.GeneratorDiagnostics)).IsEmpty();
        await Assert.That(string.Join("\n", run.CompileDiagnostics)).IsEmpty();
        if (ExpectedFiles.Updating)
        {
            ExpectedFiles.Write(name, run.MappingText);
        }

        await Assert.That(run.MappingText).IsEqualTo(ExpectedFiles.Read(name));
    }
}
