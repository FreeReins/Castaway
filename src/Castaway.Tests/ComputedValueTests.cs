using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary><c>[MapWith]</c> methods that take the whole source, and <c>[assembly: MapWith]</c>: what's wrong, and where.</summary>
public class ComputedValueTests
{
    private const string Types = """

        public class A
        {
            public int Id { get; set; }
            public string Key { get; set; } = "";
        }

        public class B
        {
            public int Id { get; set; }
            public bool HasKey { get; set; }
        }

        public static class Conv
        {
            public static bool HasKey(A a) => a.Key.Length > 0;
            public static string Wrong(A a) => a.Key;
            public static int Whole(A a) => a.Id * 2;
        }
        """;

    private const string Mapping = "[assembly: MapsTo(typeof(A), typeof(B), Direction = MapDirection.To, Ignore = new[] { \"Key\" })]";

    [Test]
    [Arguments("typeof(Conv), \"HasKey\"", "it doesn't say which property it converts. Write [assembly: MapWith(typeof(Type), nameof(Type.Property), typeof(Converter), nameof(Converter.Method))].")]
    [Arguments("typeof(B), \"Nope\", typeof(Conv), \"HasKey\"", "B has no property named Nope. Fix the name, or remove the attribute.")]
    public async Task Reports_an_assembly_attribute_that_converts_nothing(string arguments, string reason)
    {
        var run = Run($"{Mapping}\n[assembly: MapWith({arguments})]");
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001", "CAST026"]);
        var diagnostic = run.GeneratorDiagnostics.Single(d => d.Id == "CAST026");
        await Assert.That(diagnostic.GetMessage()).IsEqualTo("[MapWith] on the assembly can't be used, because " + reason);
        await Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(3);
    }

    [Test]
    public async Task Reports_a_second_converter_for_one_property()
    {
        const string converter = "\n[assembly: MapWith(typeof(B), \"HasKey\", typeof(Conv), \"HasKey\")]";
        var run = Run(Mapping + converter + converter);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST026"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo(
            "[MapWith] on the assembly can't be used, because B.HasKey already has a [MapWith]. Keep one of them.");
        await Assert.That(run.MappingText).Contains("HasKey = global::Conv.HasKey(source),");
    }

    [Test]
    [Arguments("[MapWith(typeof(B), \"X\", typeof(Conv), \"Read\")]", "on a property it takes only the converter and its methods. Remove the type and the property's name, or move it to the assembly.")]
    [Arguments("[MapWith(typeof(Conv), \"Read\")] [MapWith(typeof(Conv), \"Read\")]", "the property already has one. Keep one of them.")]
    public async Task Reports_the_wrong_form_on_a_property(string attribute, string reason)
    {
        var run = GeneratorHarness.Run($$"""
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A { public int X { get; set; } }

            public class B
            {
                {{attribute}}
                public int X { get; set; }
            }

            public static class Conv { public static int Read(int x) => x; }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST026"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo("[MapWith] on B.X can't be used, because " + reason);
    }

    [Test]
    public async Task Reports_a_method_that_does_not_take_the_source()
    {
        var run = Run(Mapping + "\n[assembly: MapWith(typeof(B), \"HasKey\", typeof(Conv), \"Wrong\")]");
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST003"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo(
            "[MapWith] on B.HasKey needs a static method Conv.Wrong that takes A and returns bool. Add it, or fix the name.");
    }

    [Test]
    public async Task A_matched_property_can_be_computed_from_the_whole_source_too()
    {
        var run = Run($"{Mapping}\n[assembly: MapWith(typeof(B), \"HasKey\", typeof(Conv), \"HasKey\")]\n[assembly: MapWith(typeof(B), \"Id\", typeof(Conv), \"Whole\")]");
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Id = global::Conv.Whole(source),");
        await Assert.That(run.MappingText).Contains("destination.HasKey = global::Conv.HasKey(source);");
    }

    [Test]
    public async Task A_converter_on_a_source_that_is_only_read_does_not_hide_a_missing_match()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                [MapWith(typeof(Conv), "Read")]
                public int X { get; set; }
            }

            public class B { }

            public static class Conv { public static int Read(int x) => x; }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001"]);
    }

    [Test]
    public async Task Computes_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            "using Castaway;\n" + Mapping + "\n[assembly: MapWith(typeof(B), \"HasKey\", typeof(Conv), \"HasKey\")]\n" + Types,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    private static GeneratorRun Run(string attributes) => GeneratorHarness.Run("using Castaway;\n" + attributes + "\n" + Types);

    [Test]
    public async Task Leaves_alone_a_converter_on_a_property_nothing_can_set()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(B))]
            [MapsTo(typeof(D))]
            public class A
            {
                public int Id { get; set; }

                [MapWith(typeof(Conv), "Read", "Write")]
                public int X => 1;
            }

            public class B
            {
                public int Id { get; set; }
                public string X { get; set; } = "";
            }

            public class D
            {
                public int Id { get; set; }
            }

            public static class Conv
            {
                public static string Read(int value) => value.ToString();
                public static int Write(string value) => int.Parse(value);
            }
            """);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    [Arguments("string")]
    [Arguments("string?")]
    public async Task Runs_for_a_name_that_spells_a_path_whose_parts_are_null(string type)
    {
        await Assert.That(GeneratorHarness.RunCheck($$"""
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public Customer? Customer { get; set; }
            }

            public class Customer
            {
                public string Name { get; set; } = "";
            }

            public class B
            {
                [MapWith(typeof(Conv), nameof(Conv.Full))]
                public {{type}} CustomerName { get; set; } = "";
            }

            public static class Conv
            {
                public static string Full(A a) => a.Customer?.Name ?? "nobody";
            }

            public static class Check
            {
                public static string Run() => new A().ToB().CustomerName == "nobody" ? "ok" : "converter skipped";
            }
            """)).IsEqualTo("ok");
    }
}
