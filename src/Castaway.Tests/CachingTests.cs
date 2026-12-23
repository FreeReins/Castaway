using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary>An edit that doesn't touch a mapping must not make the generator redo or rewrite anything.</summary>
public class CachingTests
{
    [Test]
    [Arguments(nameof(Sources.Nested))]
    [Arguments(nameof(Sources.External))]
    [Arguments(nameof(Sources.Computed))]
    [Arguments(nameof(Sources.Shared))]
    [Arguments(nameof(Sources.Children))]
    [Arguments(nameof(Sources.Paths))]
    [Arguments(nameof(Sources.Values))]
    [Arguments(nameof(Sources.Ignored))]
    [Arguments(nameof(Sources.Access))]
    public async Task An_unrelated_edit_leaves_every_step_cached(string name)
    {
        var compilation = GeneratorHarness.Compilation((string)typeof(Sources).GetField(name)!.GetValue(null)!);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation);

        var edited = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(
            "namespace Elsewhere { public class Unrelated { public int Value { get; set; } } }",
            new CSharpParseOptions(LanguageVersion.Latest)));
        var result = driver.RunGenerators(edited).GetRunResult().Results[0];

        foreach (var step in new[] { TrackingNames.Mappings, TrackingNames.MethodTable, TrackingNames.ClassNames, TrackingNames.Options, TrackingNames.Inputs })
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

    [Test]
    public async Task A_blank_line_above_a_mapping_rewrites_nothing()
    {
        var reasons = InputReasons(Sources.Nested, text => "\n" + text);
        await Assert.That(reasons).IsNotEmpty();
        await Assert.That(reasons.All(r => r is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue()
            .Because($"inputs reported {string.Join(", ", reasons)}");
    }

    [Test]
    public async Task A_mapping_edit_rewrites_only_that_mapping()
    {
        var reasons = InputReasons(Sources.Nested, text => text
            .Replace("public class OrderEntity\n    {", "public class OrderEntity\n    {\n        public int Added { get; set; }")
            .Replace("public class Order\n    {", "public class Order\n    {\n        public int Added { get; set; }"));
        await Assert.That(reasons.Count(r => r == IncrementalStepRunReason.Modified)).IsEqualTo(1)
            .Because($"inputs reported {string.Join(", ", reasons)}");
        await Assert.That(reasons.Count(r => r is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsEqualTo(reasons.Count - 1);
    }

    /// <summary>Runs the generator, edits the one source file, runs again, and returns why each file's input ran.</summary>
    private static List<IncrementalStepRunReason> InputReasons(string source, Func<string, string> edit)
    {
        var compilation = GeneratorHarness.Compilation(source);
        var driver = GeneratorHarness.Driver().RunGenerators(compilation);
        var tree = compilation.SyntaxTrees.Single();
        var edited = edit(tree.GetText().ToString());
        if (edited == tree.GetText().ToString())
        {
            throw new InvalidOperationException("The edit changed nothing.");
        }

        var newTree = tree.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(edited));
        var result = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, newTree)).GetRunResult().Results[0];
        return result.TrackedSteps[TrackingNames.Inputs].SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();
    }
}
