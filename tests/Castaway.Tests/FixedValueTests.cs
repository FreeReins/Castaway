using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary><c>[MapValue]</c>: values a property can't take, and attributes it can't be combined with.</summary>
public class FixedValueTests
{
    [Test]
    [Arguments("bool X { get; set; }", "\"yes\"", "B.X is bool, and the value is string. Use a constant of type bool.")]
    [Arguments("int X { get; set; }", "1.5", "B.X is int, and the value is double. Use a constant of type int.")]
    [Arguments("byte X { get; set; }", "300", "B.X is byte, and the value is int. Use a constant of type byte.")]
    [Arguments("System.DayOfWeek X { get; set; }", "1", "B.X is DayOfWeek, and the value is int. Use a constant of type DayOfWeek.")]
    [Arguments("int X { get; set; }", "null", "B.X can't hold null. Make it nullable, or give a value.")]
    [Arguments("int[]? X { get; set; }", "new[] { 1 }", "the value isn't a simple constant. [MapValue] can't hold that type, so use [MapWith] with a method that returns the value.")]
    [Arguments("System.Type? X { get; set; }", "typeof(int)", "the value isn't a simple constant. [MapValue] can't hold that type, so use [MapWith] with a method that returns the value.")]
    [Arguments("System.Guid X { get; set; }", "\"a\"", "B.X is Guid, and the value is string. [MapValue] can't hold that type, so use [MapWith] with a method that returns the value.")]
    [Arguments("decimal X { get; set; }", "\"1\"", "B.X is decimal, and the value is string. Use a number a decimal can hold, such as 1.5.")]
    [Arguments("decimal X { get; set; }", "1e300", "B.X is decimal, and the value is double. Use a number a decimal can hold, such as 1.5.")]
    [Arguments("int X { get; }", "1", "B.X can't be set. Give it a set accessor, or remove [MapValue].")]
    public async Task Reports_a_value_the_property_can_not_take(string property, string value, string reason)
    {
        var run = GeneratorHarness.Run(Source($"[MapValue({value})] public {property}"));
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST022"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo("[MapValue] on B.X can't be used, because " + reason);
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    [Arguments("decimal", "1.1", "1.1M")]
    [Arguments("decimal?", "-0.25f", "-0.25M")]
    [Arguments("decimal", "2", "2")]
    public async Task Takes_a_number_for_a_decimal(string type, string value, string literal)
    {
        var run = GeneratorHarness.Run(Source($"[MapValue({value})] public {type} X {{ get; set; }}"));
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains($"X = {literal},");
    }

    [Test]
    public async Task Reports_a_wrong_value_on_a_type_that_is_only_read_and_once_for_two_mappings()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            [MapsTo(typeof(C), Direction = MapDirection.To)]
            public class A
            {
                [MapValue("no")]
                public int X { get; set; }
            }

            public class B { }

            public class C { }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST022"]);
    }

    [Test]
    [Arguments("MapFrom(\"Id\")", "MapFrom")]
    [Arguments("MapIgnore", "MapIgnore")]
    public async Task Reports_an_attribute_that_says_something_else(string attribute, string name)
    {
        var run = GeneratorHarness.Run(Source($"[{attribute}, MapValue(1)] public int X {{ get; set; }}"));
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).Contains("CAST023");
        await Assert.That(run.GeneratorDiagnostics.First(d => d.Id == "CAST023").GetMessage()).IsEqualTo(
            $"B.X has both [MapValue] and [{name}], which say different things about where its value comes from. Keep one of them.");
    }

    [Test]
    public async Task Ignore_on_one_mapping_wins_over_the_value()
    {
        var run = GeneratorHarness.Run(Source("[MapValue(1)] public int X { get; set; }") + """


            [MapsTo(typeof(B), Ignore = new[] { "X" })]
            public class D
            {
                public int Id { get; set; }
            }
            """);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("public static class DMapping");
        await Assert.That(run.MappingText.Split("class DMapping")[1]).DoesNotContain("X = 1");
    }

    [Test]
    public async Task Sets_values_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(Source("[MapValue(true)] public bool X { get; set; }"), LanguageVersion.CSharp7_3, netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("X = true,");
        await Assert.That(run.MappingText).Contains("destination.X = true;");
    }

    private static string Source(string property) => $$"""
        using Castaway;

        [MapsTo(typeof(B))]
        public class A
        {
            public int Id { get; set; }
        }

        public class B
        {
            public int Id { get; set; }
            {{property}}
        }
        """;
}
