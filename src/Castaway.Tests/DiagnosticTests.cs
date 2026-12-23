namespace Castaway.Tests;

/// <summary>Every CAST diagnostic: its id, the line it points at, and its message.</summary>
public class DiagnosticTests
{
    private const string Header = """
        using System.Collections.Generic;
        using Castaway;

        """;

    [Test]
    [Arguments(
        "CAST001",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public int Id { get; set; }
            public int Extra { get; set; }
        }

        public class B
        {
            public int Id { get; set; }
            public int Other { get; set; }
        }
        """,
        7,
        "A.Extra has no match on B. Add it there, mark it [MapIgnore], or name it in Ignore on [MapsTo].")]
    [Arguments(
        "CAST002",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            [MapFrom("Nope")]
            public int Id { get; set; }
        }

        public class B
        {
            public int Id { get; set; }
        }
        """,
        7,
        "A.Id has [MapFrom(\"Nope\")], but B has no property named Nope. Fix the name, or remove the attribute.")]
    [Arguments(
        "CAST002",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public int Id { get; set; }
        }

        public class B
        {
            [MapFrom("Nope")]
            public int Id { get; set; }
        }
        """,
        12,
        "B.Id has [MapFrom(\"Nope\")], but A has no property named Nope. Fix the name, or remove the attribute.")]
    [Arguments(
        "CAST003",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            [MapWith(typeof(Conv), "Read", "Write")]
            public int Id { get; set; }
        }

        public class B
        {
            public string Id { get; set; } = "";
        }

        public static class Conv
        {
            public static string Read(int value) => value.ToString();
            public static int Write(int value) => value;
        }
        """,
        7,
        "[MapWith] on A.Id needs a static method Conv.Write that takes string and returns int. Add it, or fix the name.")]
    [Arguments(
        "CAST004",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public string? Name { get; set; }
        }

        public class B
        {
            public string Name { get; set; } = "";
        }
        """,
        11,
        "A.Name can be null, but B.Name can't. Make B.Name nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST004",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public List<string?> Names { get; set; } = new();
        }

        public class B
        {
            public List<string> Names { get; set; } = new();
        }
        """,
        11,
        "An item of A.Names can be null, but an item of B.Names can't. Make an item of B.Names nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST005",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public long Size { get; set; }
        }

        public class B
        {
            public int Size { get; set; }
        }
        """,
        11,
        "A.Size is long and B.Size is int, and there's no mapping between them. Add [MapsTo] to one of the types, or convert it with [MapWith].")]
    [Arguments(
        "CAST005",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public List<long> Sizes { get; set; } = new();
        }

        public class B
        {
            public List<int> Sizes { get; set; } = new();
        }
        """,
        11,
        "A.Sizes is List<long> and B.Sizes is List<int>, and there's no mapping between them. Add [MapsTo] to one of the types, or convert it with [MapWith].")]
    [Arguments(
        "CAST006",
        """
        public class Outer
        {
            [MapsTo(typeof(B))]
            private class A
            {
            }
        }

        public class B
        {
        }
        """,
        6,
        "A must be public or internal to be mapped. Make it public or internal.")]
    [Arguments(
        "CAST006",
        """
        public class Outer
        {
            [MapsTo(typeof(B))]
            public class A
            {
            }

            protected class B
            {
            }
        }
        """,
        5,
        "B must be public or internal to be mapped. Make it public or internal.")]
    [Arguments(
        "CAST007",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public int Id { get; set; }
        }

        public abstract class B
        {
            public int Id { get; set; }
        }
        """,
        3,
        "B needs a public or internal constructor, and can't be abstract, to be mapped to. Add one, or map only the other way with Direction.")]
    [Arguments(
        "CAST007",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            private A(int id) => Id = id;
            public int Id { get; set; }
        }

        public class B
        {
            public int Id { get; set; }
        }
        """,
        3,
        "A needs a public or internal constructor, and can't be abstract, to be mapped to. Add one, or map only the other way with Direction.")]
    [Arguments(
        "CAST008",
        """
        [MapsTo(typeof(B))]
        public class A<T>
        {
        }

        public class B
        {
        }
        """,
        4,
        "A is generic, and generic types can't be mapped yet. Map a non-generic type instead.")]
    [Arguments(
        "CAST008",
        """
        [MapsTo(typeof(B<int>))]
        public class A
        {
        }

        public class B<T>
        {
        }
        """,
        3,
        "B is generic, and generic types can't be mapped yet. Map a non-generic type instead.")]
    [Arguments(
        "CAST009",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            [MapWith(typeof(Conv), "Read")]
            public int Id { get; set; }
        }

        public class B
        {
            public string Id { get; set; } = "";
        }

        public static class Conv
        {
            public static string Read(int value) => value.ToString();
        }
        """,
        7,
        "[MapWith] on A.Id names no method to convert from B back to A. Add a second method name, or set Direction = MapDirection.To on [MapsTo].")]
    [Arguments(
        "CAST010",
        """
        [MapsTo(typeof(B), ToMethod = "Map")]
        [MapsTo(typeof(C), ToMethod = "Map", Direction = MapDirection.To)]
        public class A
        {
        }

        public class B
        {
        }

        public class C
        {
        }
        """,
        4,
        "Two mappings in AMapping would both make a method named Map that takes global::A. Set ToMethod or FromMethod on one of them.")]
    [Arguments(
        "CAST011",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            [MapWith(typeof(Conv), "Same", "Same")]
            public int Id { get; set; }
        }

        public class B
        {
            [MapWith(typeof(Conv), "Same", "Same")]
            public int Id { get; set; }
        }

        public static class Conv
        {
            public static int Same(int value) => value;
        }
        """,
        13,
        "A.Id and B.Id both have [MapWith]. Keep it on one of them.")]
    [Arguments(
        "CAST013",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public int Id { get; set; }
        }

        public class B
        {
            public B(int id) => Id = id;
            public B(long id) => Id = (int)id;
            public int Id { get; }
        }
        """,
        3,
        "B has 2 constructors with 1 parameters, so Castaway can't tell which to use. Make all but one of them private, or add a parameterless constructor.")]
    [Arguments(
        "CAST014",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public int Id { get; set; }
        }

        public class B
        {
            public B(int id, int extra) => (Id, Extra) = (id, extra);
            public int Id { get; }
            public int Extra { get; }
        }
        """,
        11,
        "B(extra) has no match on A. Add a property named Extra to A, or link one with [MapFrom]. Constructor parameters can't be ignored.")]
    [Arguments(
        "CAST014",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public int Id { get; set; }
        }

        public record B(int Id, [property: MapIgnore] int Extra);
        """,
        9,
        "B(Extra) has no match on A. Add a property named Extra to A, or link one with [MapFrom]. Constructor parameters can't be ignored.")]
    [Arguments(
        "CAST014",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public int Id { get; set; }
        }

        public class B
        {
            public B(int id, int code) => Id = id + code;
            public int Id { get; }
        }
        """,
        11,
        "B(code) has no match on A. Add a property named Code to A, or link one with [MapFrom]. Constructor parameters can't be ignored.")]
    public async Task Reports(string id, string body, int line, string message)
    {
        var run = GeneratorHarness.Run(Header + body);
        var diagnostic = run.GeneratorDiagnostics.FirstOrDefault(d => d.Id == id);
        await Assert.That(diagnostic).IsNotNull();
        await Assert.That(diagnostic!.GetMessage()).IsEqualTo(message);
        await Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(line);
    }

    [Test]
    public async Task Reports_a_record_property_with_no_match_once()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(B))]
            public class A
            {
                public int Id { get; set; }
            }

            public record B(int Id, int Extra);
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo("B.Extra has no match on A. Add it there, mark it [MapIgnore], or name it in Ignore on [MapsTo].");
    }

    [Test]
    public async Task Writes_a_default_argument_where_a_parameter_has_no_value()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public string? Name { get; set; }
            }

            public record B(string Name, int Code);
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001", "CAST004"]);
        await Assert.That(run.MappingText).Contains("default!,");
        await Assert.That(run.MappingText).Contains("default!);");
    }

    [Test]
    public async Task Ignores_unmatched_properties_marked_MapIgnore_on_either_side()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(B))]
            public class A
            {
                [MapIgnore]
                public int Extra { get; set; }
                [MapIgnore]
                public int Same { get; set; }
            }

            public class B
            {
                [MapIgnore]
                public int Other { get; set; }
                public int Same { get; set; }
            }
            """);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).DoesNotContain("Same =");
    }
}
