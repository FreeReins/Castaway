using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary><c>[MapOrderBy]</c> and <c>[MapFromParent]</c>: mistakes, and a save and a query through Entity Framework Core.</summary>
public class ChildrenTests
{
    private const string Entities = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;
        using Microsoft.Data.Sqlite;
        using Microsoft.EntityFrameworkCore;

        [MapsTo(typeof(Recipe))]
        public class RecipeEntity
        {
            public Guid Id { get; set; }
            public string Name { get; set; } = "";

            [MapOrderBy(nameof(IngredientEntity.Position))]
            public List<IngredientEntity> Ingredients { get; set; } = new();
        }

        [MapsTo(typeof(Ingredient))]
        public class IngredientEntity
        {
            public Guid Id { get; set; }

            [MapFromParent(nameof(RecipeEntity.Id))]
            public Guid RecipeId { get; set; }

            public int Position { get; set; }
        }

        public class Recipe
        {
            public Guid Id { get; set; }
            public string Name { get; set; } = "";
            public List<Ingredient> Ingredients { get; set; } = new();
        }

        public class Ingredient
        {
            public Guid Id { get; set; }
            public int Position { get; set; }
        }

        public class RecipeContext : DbContext
        {
            public RecipeContext(DbContextOptions<RecipeContext> options) : base(options) { }

            public DbSet<RecipeEntity> Recipes => Set<RecipeEntity>();

            protected override void OnModelCreating(ModelBuilder model)
            {
                model.Entity<RecipeEntity>().Property(r => r.Id).ValueGeneratedNever();
                model.Entity<IngredientEntity>().Property(i => i.Id).ValueGeneratedNever();
                model.Entity<RecipeEntity>().HasMany(r => r.Ingredients).WithOne().HasForeignKey(i => i.RecipeId);
            }
        }

        """;

    [Test]
    public async Task Entity_framework_saves_an_updated_recipe_and_reads_its_rows_in_order()
    {
        await Assert.That(GeneratorHarness.RunCheck(Entities + """
            public static class Check
            {
                public static string Run()
                {
                    using var connection = new SqliteConnection("Data Source=:memory:");
                    connection.Open();
                    var options = new DbContextOptionsBuilder<RecipeContext>().UseSqlite(connection).Options;
                    var recipe = new Recipe { Id = Guid.NewGuid(), Name = "Soup" };
                    recipe.Ingredients.Add(new Ingredient { Id = Guid.NewGuid(), Position = 2 });
                    recipe.Ingredients.Add(new Ingredient { Id = Guid.NewGuid(), Position = 1 });
                    using (var db = new RecipeContext(options))
                    {
                        db.Database.EnsureCreated();
                        db.Recipes.Add(recipe.ToRecipeEntity());
                        db.SaveChanges();
                    }

                    recipe.Name = "Stew";
                    recipe.Ingredients[0].Position = 4;
                    recipe.Ingredients[1] = new Ingredient { Id = Guid.NewGuid(), Position = 3 };
                    using (var db = new RecipeContext(options))
                    {
                        var tracked = db.Recipes.Include(r => r.Ingredients).Single();
                        recipe.ToRecipeEntity(tracked);
                        db.ChangeTracker.DetectChanges();
                        var states = string.Join(",", db.ChangeTracker.Entries<IngredientEntity>().Select(e => e.State.ToString()).OrderBy(s => s));
                        if (states != "Added,Deleted,Modified") return states;
                        db.SaveChanges();
                    }

                    using (var db = new RecipeContext(options))
                    {
                        var query = db.Recipes.ProjectToRecipe();
                        var sql = query.ToQueryString();
                        if (!sql.Substring(sql.LastIndexOf("ORDER BY")).Contains("Position")) return "not ordered by the database:\n" + sql;
                        var read = query.Single();
                        var rows = string.Join(",", read.Ingredients.Select(i => i.Position));
                        return read.Name == "Stew" && rows == "3,4" && read.Ingredients[1].Id == recipe.Ingredients[0].Id ? "ok" : rows;
                    }
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    [Arguments("public int Items { get; set; }", "Nope", "Items isn't a collection. Put the attribute on one, or remove it.")]
    [Arguments("public List<Item> Items { get; set; } = new();", "Nope", "Item has no property named Nope. Fix the name, or remove the attribute.")]
    [Arguments("public List<Item> Items { get; set; } = new();", "Tags", "Item.Tags is List<int>, which has no order. Name another property.")]
    [Arguments("public List<Item?> Items { get; set; } = new();", "Id", "its items can be null. Make them non-nullable, or order them in a [MapWith] method.")]
    [Arguments("[MapWith(typeof(Conv), \"Same\", \"Same\")] public List<Item> Items { get; set; } = new();", "Id", "[MapWith] converts the whole collection. Order the items in its method instead.")]
    public async Task Reports_an_order_that_can_not_be_used(string property, string name, string reason)
    {
        var type = property.Contains("int Items") ? "int" : property.Contains("?") ? "List<Item?>" : "List<Item>";
        var run = GeneratorHarness.Run($$"""
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                [MapOrderBy("{{name}}")]
                {{property}}
            }

            public class B
            {
                public {{type}} Items { get; set; } = new();
            }

            public class Item
            {
                public int Id { get; set; }
                public List<int> Tags { get; set; } = new();
            }

            public static class Conv
            {
                public static List<Item> Same(List<Item> items) => items;
            }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST024"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo("[MapOrderBy] on A.Items can't be used, because " + reason);
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    [Arguments("class", "public int ParentId { get; set; }", "Nope", "Parent has no property named Nope. Fix the name, or use [MapIgnore] and set it yourself.")]
    [Arguments("class", "public int ParentId { get; init; }", "Id", "Child.ParentId is set after the object is created, and it has no set accessor. Give it one.")]
    [Arguments("struct", "public int ParentId { get; set; }", "Id", "Child is a struct, and a copy would be changed. Make it a class.")]
    [Arguments("class", "public string ParentId { get; set; } = \"\";", "Id", "Parent.Id is int and Child.ParentId is string. Give them the same type.")]
    public async Task Reports_a_parent_key_that_can_not_be_filled(string kind, string property, string name, string reason)
    {
        var run = GeneratorHarness.Run($$"""
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(ParentDto))]
            public class Parent
            {
                public int Id { get; set; }
                public List<Child> Children { get; set; } = new();
            }

            [MapsTo(typeof(ChildDto))]
            public {{kind}} Child
            {
                public Child() { }

                [MapFromParent("{{name}}")]
                {{property}}
            }

            public class ParentDto
            {
                public int Id { get; set; }
                public List<ChildDto> Children { get; set; } = new();
            }

            public class ChildDto { }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST025"]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo(
            "[MapFromParent] on Child.ParentId can't be filled for Parent.Children, because " + reason);
    }

    [Test]
    public async Task A_parent_key_the_mapping_does_not_set_is_read_from_the_object_and_has_no_projection()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using Castaway;

            [MapsTo(typeof(Parent), Direction = MapDirection.To)]
            public class Draft
            {
                public List<ChildDraft> Children { get; set; } = new();
            }

            [MapsTo(typeof(Child), Direction = MapDirection.To)]
            public class ChildDraft { }

            public class Parent
            {
                [MapIgnore]
                public Guid Id { get; set; } = Guid.NewGuid();
                public List<Child> Children { get; set; } = new();
            }

            public class Child
            {
                [MapFromParent(nameof(Parent.Id))]
                public Guid ParentId { get; set; }
            }

            public static class Check
            {
                public static string Run()
                {
                    var parent = new Draft { Children = { new ChildDraft() } }.ToParent();
                    return parent.Id != Guid.Empty && parent.Children.Single().ParentId == parent.Id ? "ok" : "key lost";
                }
            }
            """;
        await Assert.That(GeneratorHarness.RunCheck(source)).IsEqualTo("ok");
        await Assert.That(GeneratorHarness.Run(source).MappingText).DoesNotContain("ProjectToParent");
    }

    [Test]
    public async Task Orders_and_fills_keys_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            """
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(ParentDto))]
            public class Parent
            {
                public int Id { get; set; }
                [MapOrderBy("Name")]
                public List<Child> Children { get; set; }
            }

            [MapsTo(typeof(ChildDto))]
            public class Child
            {
                [MapFromParent("Id")]
                public int ParentId { get; set; }
                public string Name { get; set; }
            }

            public class ParentDto
            {
                public int Id { get; set; }
                public List<ChildDto> Children { get; set; }
            }

            public class ChildDto
            {
                public string Name { get; set; }
            }
            """,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("if (!(result.Children is null))");
    }

    [Test]
    public async Task Updating_skips_the_key_of_a_rebuilt_part_that_is_null_and_can_not_be_set()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using Castaway;

            [MapsTo(typeof(Flat), Direction = MapDirection.From)]
            public class Outer
            {
                public Inner? Inner { get; set; }
            }

            public class Inner
            {
                public string Name { get; set; } = "";
                public Child? C { get; init; }
            }

            [MapsTo(typeof(ChildDto))]
            public class Child
            {
                public int Id { get; set; }

                [MapFromParent("Name")]
                public string ParentName { get; set; } = "";
            }

            public class ChildDto
            {
                public int Id { get; set; }
            }

            public class Flat
            {
                public string InnerName { get; set; } = "";
                public ChildDto? InnerC { get; set; }
            }

            public static class Check
            {
                public static string Run()
                {
                    var flat = new Flat { InnerName = "n", InnerC = new ChildDto { Id = 1 } };
                    var made = flat.ToOuter();
                    if (made.Inner!.C!.ParentName != "n") return "key not set";
                    var outer = new Outer { Inner = new Inner() };
                    flat.ToOuter(outer);
                    return outer.Inner.Name == "n" && outer.Inner.C is null ? "ok" : "update wrong";
                }
            }
            """)).IsEqualTo("ok");
    }
}
