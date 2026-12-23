using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary>
/// <c>[assembly: MapsTo(typeof(Source), typeof(Target))]</c>: the wrong number of types on either form, problems
/// reported at the attribute when the type isn't in source, and attributes for one type spread over several files.
/// </summary>
public class AssemblyMapsToTests
{
    private const string Header = """
        using System.Collections.Generic;
        using Castaway;

        """;

    [Test]
    public async Task Reports_an_assembly_attribute_with_one_type()
    {
        var run = GeneratorHarness.Run(Header + """
            [assembly: MapsTo(typeof(B))]

            public class B
            {
                public int Id { get; set; }
            }
            """);
        await Single(
            run,
            "CAST017",
            3,
            "[assembly: MapsTo] names one type, but on the assembly it needs two: the type to map from, then the type to map to. Add the other type, or put [MapsTo] on the class to map from instead.");
        await Assert.That(run.MappingText).IsEmpty();
    }

    [Test]
    public async Task Reports_a_class_attribute_with_two_types_and_keeps_the_others()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(A), typeof(B))]
            [MapsTo(typeof(B))]
            public class A
            {
                public int Id { get; set; }
            }

            public class B
            {
                public int Id { get; set; }
            }
            """);
        await Single(
            run,
            "CAST018",
            3,
            "[MapsTo] on A names two types, but on a class it takes only the type to map to, since A is the type mapped from. Remove the first type, or move the attribute to the assembly.");
        await Assert.That(run.MappingText).Contains("public static global::B ToB(this global::A source)");
    }

    [Test]
    public async Task Reports_a_type_that_cannot_be_mapped_at_the_attribute()
    {
        var run = GeneratorHarness.Run(Header + """
            [assembly: MapsTo(typeof(List<int>), typeof(B))]

            public class B
            {
                public int Count { get; set; }
            }
            """);
        await Single(run, "CAST008", 3, "List is generic, and generic types can't be mapped yet. Map a non-generic type instead.");
    }

    [Test]
    public async Task Reports_a_property_with_no_match_where_it_is_declared()
    {
        var run = GeneratorHarness.Run(Header + """
            [assembly: MapsTo(typeof(System.Version), typeof(B), Direction = MapDirection.To)]

            public class B
            {
                public int Major { get; set; }
                public int Patch { get; set; }
            }
            """);
        await Single(run, "CAST001", 8, "B.Patch has no match on Version. Add it there, mark it [MapIgnore], or name it in Ignore on [MapsTo].");
    }

    [Test]
    public async Task Joins_the_attributes_for_one_type_from_several_files_into_one_class()
    {
        var compilation = GeneratorHarness.Compilation(Header + """
            [assembly: MapsTo(typeof(A), typeof(B))]

            public class A
            {
                public int Id { get; set; }
            }

            public class B
            {
                public int Id { get; set; }
            }

            public class C
            {
                public int Id { get; set; }
            }
            """).AddSyntaxTrees(CSharpSyntaxTree.ParseText(
                "[assembly: Castaway.MapsTo(typeof(A), typeof(C), Direction = Castaway.MapDirection.To)]",
                new CSharpParseOptions(LanguageVersion.Latest),
                path: "Other.cs"));
        GeneratorHarness.Driver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var generated = output.SyntaxTrees.Where(t => t.FilePath.EndsWith("AMapping.g.cs", StringComparison.Ordinal)).ToList();

        await Assert.That(diagnostics).IsEmpty();
        await Assert.That(output.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning)).IsEmpty();
        await Assert.That(generated.Count).IsEqualTo(1);
        await Assert.That(generated[0].ToString()).Contains("ToB(this global::A source)");
        await Assert.That(generated[0].ToString()).Contains("ToC(this global::A source)");
    }

    private static async Task Single(GeneratorRun run, string id, int line, string message)
    {
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo([id]);
        var diagnostic = run.GeneratorDiagnostics[0];
        await Assert.That(diagnostic.GetMessage()).IsEqualTo(message);
        await Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(line);
    }
}
