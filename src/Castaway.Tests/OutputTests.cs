using Castaway.Emit;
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
    [Arguments(nameof(Sources.Constructors))]
    [Arguments(nameof(Sources.Flattening))]
    [Arguments(nameof(Sources.Enums))]
    [Arguments(nameof(Sources.Conversions))]
    [Arguments(nameof(Sources.External))]
    [Arguments(nameof(Sources.Computed))]
    [Arguments(nameof(Sources.Shared))]
    [Arguments(nameof(Sources.Children))]
    [Arguments(nameof(Sources.Paths))]
    [Arguments(nameof(Sources.Values))]
    [Arguments(nameof(Sources.Ignored))]
    [Arguments(nameof(Sources.Access))]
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
    public async Task Converts_enums_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            """
            using System.Collections.Generic;
            using Castaway;

            public enum Status { Draft, Paid }
            public enum StatusDto { Paid = 1, Draft = 2 }
            public enum Same { Draft, Paid }

            [MapsTo(typeof(B))]
            public class A
            {
                public Status Status { get; set; }
                public Status? Previous { get; set; }
                public Status Same { get; set; }
                public Status Text { get; set; }
                public Status? MaybeText { get; set; }
                public List<Status> History { get; set; }
            }

            public class B
            {
                public StatusDto Status { get; set; }
                public StatusDto? Previous { get; set; }
                public Same Same { get; set; }
                public string Text { get; set; }
                public string MaybeText { get; set; }
                public StatusDto[] History { get; set; }
            }
            """,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Same = (global::Same)source.Same,");
        await Assert.That(run.MappingText).Contains("MaybeText = source.MaybeText is null ? (global::Status?)null : MapEnum");
    }

    [Test]
    public async Task Converts_values_and_text_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            """
            using System;
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                public int Count { get; set; }
                public double? Ratio { get; set; }
                public DateTime At { get; set; }
                public Guid Id { get; set; }
                public List<int> Sizes { get; set; }
            }

            public class B
            {
                public string Count { get; set; }
                public string Ratio { get; set; }
                public string At { get; set; }
                public string Id { get; set; }
                public string[] Sizes { get; set; }
            }
            """,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Ratio = source.Ratio is null ? null : source.Ratio.Value.ToString(\"R\", global::System.Globalization.CultureInfo.InvariantCulture),");
        await Assert.That(run.MappingText).Contains("Ratio = source.Ratio is null ? (double?)null : double.Parse(source.Ratio, global::System.Globalization.CultureInfo.InvariantCulture),");
        await Assert.That(run.MappingText).Contains("Id = global::System.Guid.Parse(source.Id),");
    }

    [Test]
    public async Task Flattens_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            """
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public Inner Inner { get; set; }
            }

            public class B
            {
                public string InnerName { get; set; }
                public int InnerSize { get; set; }

                [MapWith(typeof(Conv), nameof(Conv.Twice))]
                public int? InnerTwice { get; set; }
            }

            public class Inner
            {
                public string Name { get; set; }
                public int Size { get; set; }
                public int Twice { get; set; }
            }

            public static class Conv
            {
                public static int Twice(int value) { return value * 2; }
            }
            """,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("InnerName = source.Inner?.Name,");
        await Assert.That(run.MappingText).Contains("InnerSize = source.Inner.Size,");
        await Assert.That(run.MappingText).Contains("InnerTwice = source.Inner is null ? default(int?) : global::Conv.Twice(source.Inner.Twice),");
    }

    [Test]
    public async Task Unflattens_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            """
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                public Inner Inner { get; set; }
            }

            public class B
            {
                public string InnerName { get; set; }
                public int InnerSpotX { get; set; }
            }

            public class Inner
            {
                public string Name { get; set; }
                public Spot Spot { get; set; }
            }

            public struct Spot
            {
                public int X { get; set; }
            }
            """,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("if (destination.Inner is null)");
        await Assert.That(run.MappingText).Contains("destination.Inner.Name = source.InnerName;");
        await Assert.That(run.MappingText).Contains("destination.Inner.Spot = new global::Spot");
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
        var text = WithoutVersion(run.MappingText);
        if (ExpectedFiles.Updating)
        {
            ExpectedFiles.Write(name, text);
        }

        await Assert.That(text).IsEqualTo(ExpectedFiles.Read(name));
    }

    /// <summary>
    /// Puts {version} where the generator stamps its own version, which the release workflow sets, so the expected
    /// files hold none. A stamp that isn't the assembly's version stays as it is and fails the comparison.
    /// </summary>
    private static string WithoutVersion(string code) =>
        code.Replace($"GeneratedCode(\"Castaway\", \"{MappingEmitter.Version}\")", "GeneratedCode(\"Castaway\", \"{version}\")");
}
