namespace Castaway.Tests;

/// <summary>Paths in <c>[MapFrom]</c> that can't be followed, can't hold null, or can't be mapped back.</summary>
public class MapFromPathTests
{
    [Test]
    [Arguments("Nope.Name", "B", "Nope")]
    [Arguments("Inner.Nope", "Inner", "Nope")]
    [Arguments("Inner.", "Inner", "")]
    [Arguments("Inner.Spot.X", "Spot?", "X")]
    [Arguments("Inner.Numbers.Length", "int[]", "Length")]
    public async Task Reports_the_part_of_a_path_that_does_not_exist(string path, string type, string part)
    {
        var run = GeneratorHarness.Run(Source($"[MapFrom(\"{path}\")] public int Value {{ get; set; }}", "Direction = MapDirection.From"));
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).Contains("CAST002");
        await Assert.That(run.GeneratorDiagnostics.Single(d => d.Id == "CAST002").GetMessage()).IsEqualTo(
            $"A.Value has [MapFrom(\"{path}\")], but {type} has no property named {part}. Fix the name, or remove the attribute.");
    }

    [Test]
    public async Task Reports_a_path_that_can_be_null_into_a_property_that_can_not()
    {
        var run = GeneratorHarness.Run(Source("[MapFrom(\"Maybe.Name\")] public string Value { get; set; } = \"\";", "Direction = MapDirection.From"));
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).Contains("CAST004");
    }

    [Test]
    public async Task Reports_a_path_that_can_not_be_set_on_the_way_back()
    {
        var run = GeneratorHarness.Run(Source("[MapFrom(\"Inner.Fixed\")] public int Value { get; set; }", "Ignore = new[] { \"Maybe\" }"));
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST015"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).Contains("because Inner.Fixed can't be set");
    }

    [Test]
    public async Task A_root_left_out_of_the_mapping_is_read_but_not_rebuilt()
    {
        var run = GeneratorHarness.Run(Source("[MapFrom(\"Inner.Name\")] public string Value { get; set; } = \"\";", "Ignore = new[] { \"Inner\", \"Maybe\" }"));
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Value = source.Inner.Name,");
        await Assert.That(run.MappingText).DoesNotContain("new global::Inner");
    }

    private static string Source(string property, string setting) => $$"""
        using Castaway;

        [MapsTo(typeof(B), {{setting}})]
        public class A
        {
            {{property}}
        }

        public class B
        {
            public Inner Inner { get; set; } = new();
            public Inner? Maybe { get; set; }
        }

        public class Inner
        {
            public string Name { get; set; } = "";
            public int Fixed { get; } = 1;
            public Spot? Spot { get; set; }
            public int[] Numbers { get; set; } = new int[0];
        }

        public struct Spot
        {
            public int X { get; set; }
        }
        """;
}
