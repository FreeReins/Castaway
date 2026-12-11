using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary><c>Inputs</c> on <c>[MapsTo]</c>: properties that can't be one, nested mappings, shared objects and queries.</summary>
public class InputTests
{
    [Test]
    [Arguments("[MapValue(1)] public int X { get; set; }", "\"X\"", "B.X", "[MapValue] already says where its value comes from. Keep one of them.")]
    [Arguments("[MapIgnore] public int X { get; set; }", "\"X\"", "B.X", "it's left out with Ignore or [MapIgnore]. Keep one of them.")]
    [Arguments("public int X { get; }", "\"X\"", "B.X", "it can't be set. Give it a set accessor, or remove it from Inputs.")]
    [Arguments("public B? X { get; set; }", "\"X\"", "B.X", "it's a B itself, so the method would look like the one that updates a B. Leave it out with Ignore, and set it yourself.")]
    [Arguments("", "\"Secret\"", "A.Secret", "this mapping only reads A. Use Ignore to leave it out.")]
    public async Task Reports_a_property_that_can_not_be_an_input(string property, string input, string label, string reason)
    {
        var run = GeneratorHarness.Run($$"""
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To, Inputs = new[] { {{input}} })]
            public class A
            {
                public int Id { get; set; }
                {{(label == "A.Secret" ? "public int Secret { get; set; }" : string.Empty)}}
            }

            public class B
            {
                public int Id { get; set; }
                {{property}}
            }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST027"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo($"Inputs on [MapsTo] names {label}, which can't be an input, because {reason}");
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    public async Task Reports_a_name_that_neither_type_has()
    {
        var run = GeneratorHarness.Run("""
            [Castaway.MapsTo(typeof(B), Inputs = new[] { "Nope" })]
            public class A { }

            public class B { }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST021"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).StartsWith("Inputs on [MapsTo] names Nope, but neither A nor B");
    }

    [Test]
    public async Task Reports_a_nested_mapping_that_takes_inputs()
    {
        var run = GeneratorHarness.Run("""
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A { public List<Item> Items { get; set; } = new(); }

            public class B { public List<ItemDto> Items { get; set; } = new(); }

            [MapsTo(typeof(ItemDto), Inputs = new[] { "UserName" })]
            public class Item { }

            public class ItemDto { public string UserName { get; set; } = ""; }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST028"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo(
            "A.Items would be mapped to B.Items by a method that takes inputs (userName), which a nested mapping can't give. Convert it with [MapWith], or leave it out and set it yourself.");
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    public async Task Takes_inputs_while_preserving_references_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            """
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(B), PreserveReferences = true, Inputs = new[] { "Source", "Event" })]
            public class A
            {
                public List<Item> Items { get; set; }
            }

            public class B
            {
                public string Source { get; set; }
                public int Event { get; set; }
                public List<ItemDto> Items { get; set; }
            }

            [MapsTo(typeof(ItemDto))]
            public class Item { public int Id { get; set; } }

            public class ItemDto { public int Id { get; set; } }
            """,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("ToB(this global::A source, global::B destination, string sourceValue, int @event)");
        await Assert.That(run.MappingText).Contains("(source, sourceValue, @event, new References());");
    }

    [Test]
    public async Task Entity_framework_takes_the_inputs_as_query_parameters()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System.Linq;
            using Castaway;
            using Microsoft.Data.Sqlite;
            using Microsoft.EntityFrameworkCore;

            [MapsTo(typeof(FavouriteDto), Direction = MapDirection.To, Inputs = new[] { nameof(FavouriteDto.UserName) })]
            public class Favourite
            {
                public int Id { get; set; }

                [MapIgnore]
                public string Secret { get; set; } = "";
            }

            public class FavouriteDto
            {
                public int Id { get; set; }
                public string UserName { get; set; } = "";
            }

            public class FavouriteContext : DbContext
            {
                public FavouriteContext(DbContextOptions<FavouriteContext> options) : base(options) { }

                public DbSet<Favourite> Favourites => Set<Favourite>();
            }

            public static class Check
            {
                public static string Run()
                {
                    using var connection = new SqliteConnection("Data Source=:memory:");
                    connection.Open();
                    using var db = new FavouriteContext(new DbContextOptionsBuilder<FavouriteContext>().UseSqlite(connection).Options);
                    db.Database.EnsureCreated();
                    db.Favourites.Add(new Favourite());
                    db.SaveChanges();

                    var query = db.Favourites.ProjectToFavouriteDto("Ann").Where(f => f.UserName == "Ann");
                    var other = db.Favourites.ProjectToFavouriteDto("Bo").Single();
                    if (query.ToQueryString().Contains("Secret")) return query.ToQueryString();
                    return query.Single().UserName == "Ann" && other.UserName == "Bo" ? "ok" : "inputs mixed up";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task A_nested_mapping_uses_the_method_without_inputs_wherever_it_is_declared()
    {
        const string plain = "[MapsTo(typeof(B), Direction = MapDirection.To, Ignore = new[] { \"User\" })]";
        const string given = "[MapsTo(typeof(B), Direction = MapDirection.To, ToMethod = \"ToBFor\", Inputs = new[] { \"User\" })]";
        foreach (var attributes in new[] { plain + given, given + plain })
        {
            var run = GeneratorHarness.Run($$"""
                using Castaway;

                {{attributes}}
                public class A { public int Id { get; set; } }

                public class B { public int Id { get; set; } public string User { get; set; } = ""; }

                [MapsTo(typeof(OuterDto), Direction = MapDirection.To)]
                public class Outer { public A Item { get; set; } = new(); }

                public class OuterDto { public B Item { get; set; } = new(); }
                """);
            await Assert.That(run.GeneratorDiagnostics).IsEmpty();
            await Assert.That(run.CompileDiagnostics).IsEmpty();
            await Assert.That(run.MappingText).Contains("Item = global::AMapping.ToB(source.Item)");
        }
    }

    [Test]
    [Arguments("Secret?")]
    [Arguments("System.Collections.Generic.List<Secret>?")]
    [Arguments("Secret[]?")]
    public async Task An_input_of_an_internal_type_makes_the_mapping_internal(string type)
    {
        string Source(string setting) => $$"""
            using Castaway;

            [MapsTo(typeof(B), Inputs = new[] { "S" }{{setting}})]
            public class A { public int Id { get; set; } }

            public class B { public int Id { get; set; } internal {{type}} S { get; set; } }

            internal class Secret { }
            """;
        var run = GeneratorHarness.Run(Source(string.Empty));
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("internal static class AMapping");

        var asked = GeneratorHarness.Run(Source(", Accessibility = MapperAccessibility.Public"));
        await Assert.That(asked.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST020"]);
        await Assert.That(asked.CompileDiagnostics).IsEmpty();
    }
}
