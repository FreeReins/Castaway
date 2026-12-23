namespace Castaway.Tests;

/// <summary><c>required</c> properties a mapping leaves out of the type it creates (CAST029).</summary>
public class RequiredPropertyTests
{
    [Test]
    [Arguments("[MapsTo(typeof(B), Ignore = new[] { \"X\" })]", "public int X { get; set; }", "public required int X { get; set; }")]
    [Arguments("[MapsTo(typeof(B), Ignore = new[] { \"X\" })]", "", "public required int X { get; set; }")]
    [Arguments("[MapsTo(typeof(B))]", "[MapIgnore] public int X { get; set; }", "public required int X { get; set; }")]
    [Arguments("[MapsTo(typeof(B))]", "[MapIgnore(Direction = MapDirection.To)] public int X { get; set; }", "public required int X { get; init; }")]
    [Arguments("[MapsTo(typeof(B))]", "", "[MapFromParent(\"Id\")] public required int X { get; set; }")]
    public async Task Reports_a_required_property_left_out(string mapsTo, string onSource, string onTarget)
    {
        var run = Run(mapsTo, onSource, onTarget);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST029"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo(
            "B.X is required, but this mapping leaves it out, so it can't create a B. Remove required, or fill the property: map it, or give it a value with [MapValue] or Inputs.");
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    [Arguments("[MapsTo(typeof(B), Direction = MapDirection.From)]", "[MapIgnore] public int X { get; set; }", "public required int X { get; set; }")]
    [Arguments("[MapsTo(typeof(B), Inputs = new[] { \"X\" })]", "", "public required int X { get; set; }")]
    [Arguments("[MapsTo(typeof(B))]", "[MapIgnore] public int X { get; set; }", "[MapValue(1)] public required int X { get; set; }")]
    [Arguments("[MapsTo(typeof(B), Ignore = new[] { \"X\" })]", "", "[System.Diagnostics.CodeAnalysis.SetsRequiredMembers] public B() { X = 1; } public required int X { get; set; }")]
    public async Task Allows_one_that_gets_a_value_or_is_never_created(string mapsTo, string onSource, string onTarget)
    {
        var run = Run(mapsTo, onSource, onTarget);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    public async Task Reports_one_left_out_by_mistake_only_once()
    {
        var run = Run("[MapsTo(typeof(B))]", string.Empty, "public required int X { get; set; }");
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001"]);
    }

    private static GeneratorRun Run(string mapsTo, string onSource, string onTarget) => GeneratorHarness.Run($$"""
        using Castaway;

        {{mapsTo}}
        public class A
        {
            public int Id { get; set; }
            {{onSource}}
        }

        public class B
        {
            public int Id { get; set; }
            {{onTarget}}
        }
        """);
}
