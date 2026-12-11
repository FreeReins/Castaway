namespace Castaway.Tests;

/// <summary><c>Ignore</c> on <c>[MapsTo]</c>: names that match nothing, and what can't be left out.</summary>
public class IgnoreTests
{
    private const string Types = """
        public class Token
        {
            public int Id { get; set; }
            public string TokenHash { get; set; } = "";
        }

        public class Reply
        {
            public int Id { get; set; }
        }
        """;

    [Test]
    public async Task Reports_a_name_that_no_longer_matches_and_the_property_it_stopped_ignoring()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [assembly: MapsTo(typeof(Token), typeof(Reply), Direction = MapDirection.To, Ignore = new[] { "Hash" })]

            """ + Types);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001", "CAST021"]);
        var unknown = run.GeneratorDiagnostics.Single(d => d.Id == "CAST021");
        await Assert.That(unknown.GetMessage()).IsEqualTo(
            "Ignore on [MapsTo] names Hash, but neither Token nor Reply has a property with that name. Fix the name, or remove it.");
        await Assert.That(unknown.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(3);
    }

    [Test]
    public async Task A_name_is_matched_with_its_case()
    {
        var run = GeneratorHarness.Run(
            "[assembly: Castaway.MapsTo(typeof(Token), typeof(Reply), Ignore = new[] { \"tokenHash\" })]\n" + Types);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001", "CAST021"]);
    }

    [Test]
    public async Task An_empty_or_null_list_ignores_nothing()
    {
        foreach (var list in new[] { "new string[0]", "null" })
        {
            var run = GeneratorHarness.Run($"[assembly: Castaway.MapsTo(typeof(Token), typeof(Reply), Ignore = {list})]\n" + Types);
            await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST001"]);
        }
    }

    [Test]
    public async Task A_constructor_parameter_can_not_be_left_out_or_read_an_ignored_property()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [assembly: MapsTo(typeof(Token), typeof(Reply), Direction = MapDirection.To, Ignore = new[] { nameof(Token.TokenHash) })]

            public class Token
            {
                public int Id { get; set; }
                public string TokenHash { get; set; } = "";
            }

            public class Reply
            {
                public Reply(int id, string tokenHash) => Text = id + tokenHash;

                public string Text { get; }
            }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).Contains("CAST014");
        await Assert.That(run.MappingText).DoesNotContain("source.TokenHash");
    }
}
