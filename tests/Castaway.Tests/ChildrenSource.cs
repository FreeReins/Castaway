namespace Castaway.Tests;

/// <summary>
/// <c>[MapOrderBy]</c> and <c>[MapFromParent]</c>: rows read in order and given their parent's key on the way back,
/// through two levels, on a single nested object that can be null, on one unflattening rebuilds, and descending
/// order over plain copies.
/// Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.Children</c>.
/// </summary>
internal static class ChildrenSource
{
    public const string Text = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;
        using Kitchen;

        namespace Kitchen
        {
            [MapsTo(typeof(Recipe))]
            public class RecipeEntity
            {
                public Guid Id { get; set; }

                [MapOrderBy(nameof(IngredientEntity.Position))]
                public List<IngredientEntity> Ingredients { get; set; } = new();

                public CoverEntity? Cover { get; set; }

                [MapOrderBy(nameof(Rating.Stars), Descending = true)]
                public List<Rating> Ratings { get; set; } = new();
            }

            [MapsTo(typeof(Ingredient))]
            public class IngredientEntity
            {
                public int Id { get; set; }

                [MapFromParent(nameof(RecipeEntity.Id))]
                public Guid RecipeId { get; set; }

                public int Position { get; set; }
                public ICollection<SwapEntity> Swaps { get; set; } = new List<SwapEntity>();
            }

            [MapsTo(typeof(Swap))]
            public class SwapEntity
            {
                [MapFromParent(nameof(IngredientEntity.Id))]
                public int? IngredientId { get; set; }

                public string Name { get; set; } = "";
            }

            [MapsTo(typeof(Cover))]
            public class CoverEntity
            {
                [MapFromParent(nameof(RecipeEntity.Id))]
                public Guid RecipeId { get; set; }

                public string Url { get; set; } = "";
            }

            public class Rating
            {
                public int Stars { get; set; }
            }

            public class Recipe
            {
                public Guid Id { get; set; }
                public List<Ingredient> Ingredients { get; set; } = new();
                public Cover? Cover { get; set; }
                public Rating[] Ratings { get; set; } = new Rating[0];
            }

            public class Ingredient
            {
                public int Id { get; set; }
                public int Position { get; set; }
                public List<Swap> Swaps { get; set; } = new();
            }

            public record Swap(string Name);

            public record Cover(string Url);

            public class Box
            {
                public int Id { get; set; }
                public List<SwapEntity> Swaps { get; set; } = new();
            }

            public class Shelf
            {
                public Box Box { get; set; } = new();
            }

            [MapsTo(typeof(Shelf))]
            public class ShelfDto
            {
                public int BoxId { get; set; }
                public List<Swap> BoxSwaps { get; set; } = new();
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var entity = new RecipeEntity
                {
                    Id = Guid.NewGuid(),
                    Ingredients = { new() { Id = 2, Position = 2 }, new() { Id = 1, Position = 1, Swaps = { new() { Name = "oil" } } } },
                    Ratings = { new() { Stars = 1 }, new() { Stars = 5 } },
                };
                var recipe = entity.ToRecipe();
                if (string.Join(",", recipe.Ingredients.Select(i => i.Id)) != "1,2") return "not in order";
                if (string.Join(",", recipe.Ratings.Select(r => r.Stars)) != "5,1") return "not in descending order";
                var projected = new[] { entity }.AsQueryable().ProjectToRecipe().Single();
                if (string.Join(",", projected.Ingredients.Select(i => i.Id)) != "1,2" || projected.Ratings[0].Stars != 5) return "projection not in order";

                recipe.Cover = new Cover("a.jpg");
                var back = recipe.ToRecipeEntity();
                if (back.Ingredients.Any(i => i.RecipeId != entity.Id) || back.Cover!.RecipeId != entity.Id) return "parent key missing";
                if (back.Ingredients[0].Swaps.Single().IngredientId != 1) return "second level parent key missing";
                var query = new[] { recipe }.AsQueryable().ProjectToRecipeEntity().Single();
                if (query.Ingredients[1].RecipeId != entity.Id || query.Ingredients[0].Swaps.Single().IngredientId != 1 || query.Cover!.RecipeId != entity.Id) return "projection parent key missing";
                if (recipe.Ingredients[0].ToIngredientEntity().RecipeId != Guid.Empty) return "parent key set without a parent";

                var two = entity.Ingredients[0];
                recipe.Ingredients.RemoveAt(0);
                recipe.Ingredients.Add(new Ingredient { Id = 3, Position = 3 });
                recipe.ToRecipeEntity(entity);
                if (entity.Ingredients.Count != 2 || entity.Ingredients[0] != two || entity.Ingredients.Any(i => i.RecipeId != entity.Id)) return "update lost a row or its key";

                var held = recipe.Ingredients[0];
                entity.Ingredients[0].Position = 9;
                entity.ToRecipe(recipe);
                if (string.Join(",", recipe.Ingredients.Select(i => i.Id)) != "3,2" || recipe.Ingredients[1] != held) return "update not in order";

                var shelf = new ShelfDto { BoxId = 8, BoxSwaps = { new Swap("jam") } }.ToShelf();
                return shelf.Box.Swaps.Single().IngredientId == 8 ? "ok" : "rebuilt parent key missing";
            }
        }
        """;
}
