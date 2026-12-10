namespace Castaway.Tests;

/// <summary>
/// Unflattening's edge cases: a value that sets a whole object beside paths through it, a part with no mapping, a
/// root that can be null, and a root that can't be set. The round trips are in <see cref="FlatteningSource"/>.
/// </summary>
public class UnflatteningTests
{
    private const string Header = """
        using Castaway;

        """;

    [Test]
    public async Task A_value_for_the_whole_object_wins_over_paths_through_it()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(B))]
            public class A
            {
                public Inner Inner { get; set; } = new();
            }

            [MapsTo(typeof(SpotDto))]
            public class Spot
            {
                public int X { get; set; }
            }

            public class SpotDto
            {
                public int X { get; set; }
            }

            public class B
            {
                public SpotDto InnerSpot { get; set; } = new();
                public int InnerSpotX { get; set; }
                public string InnerName { get; set; } = "";
            }

            public class Inner
            {
                public string Name { get; set; } = "";
                public Spot Spot { get; set; } = new();
            }
            """);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Spot = global::SpotMapping.ToSpot(source.InnerSpot),");
        await Assert.That(run.MappingText).DoesNotContain("X = source.InnerSpotX");
    }

    [Test]
    public async Task A_part_with_no_mapping_is_reported_where_it_is_declared()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(B))]
            public class A
            {
                public Inner Inner { get; set; } = new();
            }

            public class B
            {
                public Other InnerSpot { get; set; } = new();
            }

            public class Inner
            {
                public Spot Spot { get; set; } = new();
            }

            public class Spot
            {
            }

            public class Other
            {
            }
            """);
        var diagnostic = run.GeneratorDiagnostics.Single(d => d.Id == "CAST005" && d.GetMessage().StartsWith("B.InnerSpot", StringComparison.Ordinal));
        await Assert.That(diagnostic.GetMessage()).IsEqualTo(
            "B.InnerSpot is Other and Inner.Spot is Spot, and there's no mapping between them. Add [MapsTo] to one of the types, or convert it with [MapWith].");
        await Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(15);
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    public async Task A_root_that_can_be_null_is_created()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(B))]
            public class A
            {
                public Inner? Inner { get; set; }
            }

            public class B
            {
                public string? InnerName { get; set; }
            }

            public class Inner
            {
                public string? Name { get; set; }
            }
            """);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Inner = new global::Inner");
    }

    [Test]
    public async Task A_root_that_can_t_be_set_is_left_alone()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(B))]
            public class A
            {
                public Inner Inner { get; } = new();
            }

            public class B
            {
                public string InnerName { get; set; } = "";
            }

            public class Inner
            {
                public Inner(string name) => Name = name;

                public Inner() : this("") { }

                public string Name { get; }
            }
            """);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).DoesNotContain("new global::Inner");
    }
}
