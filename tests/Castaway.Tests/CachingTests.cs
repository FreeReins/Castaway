using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary>An edit that doesn't touch a mapping must not make the generator redo or rewrite anything.</summary>
public class CachingTests
{
    [Test]
    public async Task An_unrelated_edit_leaves_every_step_cached()
    {
        var compilation = GeneratorHarness.Compilation(Sources.Nested);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation);

        var edited = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(
            "namespace Elsewhere { public class Unrelated { public int Value { get; set; } } }",
            new CSharpParseOptions(LanguageVersion.Latest)));
        var result = driver.RunGenerators(edited).GetRunResult().Results[0];

        foreach (var step in new[] { TrackingNames.Mappings, TrackingNames.AllMappings, TrackingNames.Options, TrackingNames.Inputs })
        {
            var reasons = result.TrackedSteps[step]
                .SelectMany(s => s.Outputs)
                .Select(o => o.Reason)
                .ToList();
            await Assert.That(reasons).IsNotEmpty();
            await Assert.That(reasons.All(r => r is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue()
                .Because($"{step} reported {string.Join(", ", reasons)}");
        }
    }

    [Test]
    public async Task A_mapping_edit_reruns_its_step()
    {
        var compilation = GeneratorHarness.Compilation(Sources.SameNames);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation);
        var tree = compilation.SyntaxTrees.Single();
        var newTree = tree.WithChangedText(tree.GetText().Replace(
            tree.GetText().ToString().IndexOf("public Guid? Token { get; init; }", StringComparison.Ordinal),
            "public Guid? Token { get; init; }".Length,
            "public Guid? Token { get; init; } public int Added { get; init; }"));
        var result = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, newTree)).GetRunResult().Results[0];

        var reasons = result.TrackedSteps[TrackingNames.Mappings].SelectMany(s => s.Outputs).Select(o => o.Reason);
        await Assert.That(reasons).Contains(IncrementalStepRunReason.Modified);
    }
}
