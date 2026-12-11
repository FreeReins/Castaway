namespace Castaway.Tests;

/// <summary>
/// <c>PreserveReferences</c> and <c>[MapIgnore(Direction = ...)]</c>: meals that share one recipe, read but never
/// written back; the same through lists and updates; objects that refer to each other; and structs and records on
/// the way.
/// Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.Shared</c>.
/// </summary>
internal static class SharedSource
{
    public const string Text = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;
        using Plans;

        [assembly: MapsTo(typeof(Spot), typeof(SpotDto))]

        namespace Plans
        {
            [MapsTo(typeof(Plan), PreserveReferences = true)]
            public class PlanEntity
            {
                public int Id { get; set; }
                public List<MealEntity> Meals { get; set; } = new();
            }

            [MapsTo(typeof(Meal))]
            public class MealEntity
            {
                public int Id { get; set; }

                [MapFromParent(nameof(PlanEntity.Id))]
                public int PlanId { get; set; }

                [MapIgnore(Direction = MapDirection.From)]
                public RecipeEntity? Recipe { get; set; }
            }

            [MapsTo(typeof(Recipe))]
            public class RecipeEntity
            {
                public string Name { get; set; } = "";
                public List<string> Tags { get; set; } = new();
            }

            public class Plan
            {
                public int Id { get; set; }
                public List<Meal> Meals { get; set; } = new();
            }

            public class Meal
            {
                public int Id { get; set; }
                public Recipe? Recipe { get; set; }
            }

            public class Recipe
            {
                public string Name { get; set; } = "";
                public List<string> Tags { get; set; } = new();
            }

            [MapsTo(typeof(PersonDto), PreserveReferences = true)]
            public class Person
            {
                public string Name { get; set; } = "";
                public Person? Partner { get; set; }
                public List<Person> Friends { get; set; } = new();
                public Spot Spot { get; set; }
                public Badge? Badge { get; set; }
            }

            public class PersonDto
            {
                public required string Name { get; set; }
                public PersonDto? Partner { get; set; }
                public PersonDto[] Friends { get; set; } = new PersonDto[0];
                public SpotDto Spot { get; set; }
                public BadgeDto? Badge { get; set; }
            }

            public struct Spot
            {
                public Badge? Badge { get; set; }
            }

            public struct SpotDto
            {
                public BadgeDto? Badge { get; set; }
            }

            [MapsTo(typeof(BadgeDto))]
            public record Badge(int Number);

            public record BadgeDto(int Number);
        }

        public static class Check
        {
            public static string Run()
            {
                var soup = new RecipeEntity { Name = "Soup", Tags = { "hot" } };
                var plan = new PlanEntity
                {
                    Id = 1,
                    Meals = { new() { Id = 1, Recipe = soup }, new() { Id = 2, Recipe = soup }, new() { Id = 3, Recipe = new() { Name = "Soup" } }, new() { Id = 4 } },
                };
                var read = plan.ToPlan();
                if (read.Meals[0].Recipe is null || !ReferenceEquals(read.Meals[0].Recipe, read.Meals[1].Recipe)) return "recipe not shared";
                if (ReferenceEquals(read.Meals[0].Recipe, read.Meals[2].Recipe) || read.Meals[3].Recipe is not null) return "different recipes shared";
                if (ReferenceEquals(read.Meals[0].Recipe, plan.ToPlan().Meals[0].Recipe)) return "shared between calls";
                if (read.Meals[0].Recipe!.Tags.Single() != "hot") return "recipe values lost";

                var back = read.ToPlanEntity();
                if (back.Meals.Any(m => m.Recipe is not null || m.PlanId != 1)) return "recipe written back or parent key missing";
                read.ToPlanEntity(plan);
                if (!ReferenceEquals(plan.Meals[0].Recipe, soup)) return "update touched the recipe";

                var plans = new[] { plan, plan, new PlanEntity { Id = 2, Meals = { new() { Id = 5, Recipe = soup } } } }.ToPlanList();
                if (plans[0] != plans[1] || !ReferenceEquals(plans[0].Meals[0].Recipe, plans[2].Meals[0].Recipe)) return "list doesn't share";

                // The meals shared a recipe and now follow different ones, so one of them needs an object of its own.
                plan.Meals[1].Recipe = new RecipeEntity { Name = "Pie" };
                var (first, meal) = (read.Meals[0].Recipe, read.Meals[1]);
                plan.ToPlan(read);
                if (read.Meals[1] != meal || read.Meals[0].Recipe != first) return "update replaced objects";
                if (read.Meals[0].Recipe!.Name != "Soup" || read.Meals[1].Recipe!.Name != "Pie") return "update mixed up recipes";
                plan.Meals[2].Recipe = soup;
                plan.ToPlan(read);
                if (!ReferenceEquals(read.Meals[2].Recipe, read.Meals[0].Recipe)) return "update doesn't share";

                var badge = new Badge(7);
                var ann = new Person { Name = "Ann", Badge = badge, Spot = new Spot { Badge = badge } };
                var bo = new Person { Name = "Bo", Partner = ann, Friends = { ann } };
                ann.Partner = bo;
                ann.Friends.Add(ann);
                var dto = ann.ToPersonDto();
                if (dto.Partner!.Partner != dto || dto.Friends.Single() != dto || dto.Partner.Friends[0] != dto) return "cycle lost";
                if (!ReferenceEquals(dto.Badge, dto.Spot.Badge) || dto.Badge!.Number != 7) return "not shared through a struct";
                var held = new PersonDto { Name = "old", Partner = new PersonDto { Name = "old" } };
                var partner = held.Partner;
                ann.ToPersonDto(held);
                return held.Name == "Ann" && held.Partner == partner && partner.Name == "Bo" && partner.Partner == held ? "ok" : "cycle lost in an update";
            }
        }
        """;
}
