namespace Castaway.Tests;

/// <summary><c>[MapIgnore(Direction = ...)]</c>: copied properties, flattened ones, constructor parameters and mappings that aren't needed.</summary>
public class IgnoreDirectionTests
{
    [Test]
    [Arguments("To", false, true)]
    [Arguments("From", true, false)]
    [Arguments("Both", false, false)]
    public async Task Leaves_the_property_out_of_one_direction(string direction, bool to, bool from)
    {
        var run = Clean($$"""
            [MapsTo(typeof(B))]
            public class A
            {
                public int Id { get; set; }

                [MapIgnore(Direction = MapDirection.{{direction}})]
                public int X { get; set; }
            }

            public class B
            {
                public int Id { get; set; }
                public int X { get; set; }
            }
            """);
        await Assert.That(Method(run, "ToB").Contains("X = source.X")).IsEqualTo(to);
        await Assert.That(Method(run, "ToA").Contains("X = source.X")).IsEqualTo(from);
    }

    [Test]
    public async Task A_nested_object_read_one_way_needs_a_mapping_only_that_way()
    {
        var run = Clean("""
            [MapsTo(typeof(B))]
            public class A
            {
                [MapIgnore(Direction = MapDirection.From)]
                public Inner? Inner { get; set; }
            }

            public class B
            {
                public InnerDto? Inner { get; set; }
            }

            [MapsTo(typeof(InnerDto), Direction = MapDirection.To)]
            public class Inner { }

            public class InnerDto { }
            """);
        await Assert.That(Method(run, "ToB")).Contains("InnerMapping.ToInnerDto(source.Inner)");
    }

    [Test]
    public async Task A_flattened_root_is_read_but_not_rebuilt()
    {
        var run = Clean("""
            [MapsTo(typeof(B))]
            public class A
            {
                [MapIgnore(Direction = MapDirection.From)]
                public Inner Inner { get; set; } = new();
            }

            public class B
            {
                public string InnerName { get; set; } = "";
            }

            public class Inner
            {
                public string Name { get; set; } = "";
            }
            """);
        await Assert.That(Method(run, "ToB")).Contains("InnerName = source.Inner.Name");
        await Assert.That(Method(run, "ToA")).DoesNotContain("Inner");
    }

    [Test]
    public async Task A_constructor_parameter_can_not_be_left_out_one_way()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                [MapIgnore(Direction = MapDirection.To)]
                public int X { get; set; }
            }

            public record B(int X);
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST014"]);
    }

    [Test]
    public async Task An_unmatched_property_still_needs_a_match_for_the_other_direction()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                [MapIgnore(Direction = MapDirection.From)]
                public int X { get; set; }
            }

            public class B { }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001"]);
    }

    private static GeneratorRun Clean(string source)
    {
        var run = GeneratorHarness.Run("using Castaway;\n\n" + source);
        var problems = run.GeneratorDiagnostics.Concat(run.CompileDiagnostics).ToList();
        return problems.Count == 0 ? run : throw new InvalidOperationException(string.Join("\n", problems));
    }

    /// <summary>The generated method that creates an object, from its signature to the next summary.</summary>
    private static string Method(GeneratorRun run, string name)
    {
        var start = run.MappingText.IndexOf($" {name}(this", StringComparison.Ordinal);
        return run.MappingText[start..run.MappingText.IndexOf("/// <summary>", start, StringComparison.Ordinal)];
    }
}
