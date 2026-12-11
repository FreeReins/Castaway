namespace Castaway.Tests;

/// <summary>
/// Values from the whole source and from the caller: <c>[MapWith]</c> methods that take the object, on a property and on
/// the assembly; and <c>Inputs</c>, in create, update, list and projection methods, for constructor parameters and
/// properties, with names the methods use themselves.
/// Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.Computed</c>.
/// </summary>
internal static class ComputedSource
{
    public const string Text = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using App;
        using Castaway;
        using Vendor;

        [assembly: MapsTo(typeof(Model), typeof(ModelReply), Direction = MapDirection.To, Ignore = new[] { nameof(Model.ApiKey) })]
        [assembly: MapWith(typeof(ModelReply), nameof(ModelReply.HasApiKey), typeof(Compute), nameof(Compute.HasApiKey))]
        [assembly: MapWith(typeof(ModelReply), nameof(ModelReply.Name), typeof(Compute), nameof(Compute.Trim))]
        [assembly: MapsTo(typeof(Book), typeof(BookReply), Direction = MapDirection.To, Inputs = new[] { nameof(BookReply.Recipes), nameof(BookReply.Source) })]

        namespace Vendor
        {
            public class Model
            {
                public string Name { get; set; } = "";
                public string ApiKey { get; set; } = "";
            }

            public record ModelReply(string Name, bool HasApiKey);

            public class Book
            {
                public int Id { get; set; }
            }

            public record BookReply(int Id, int Recipes, string? Source);
        }

        namespace App
        {
            public static class Compute
            {
                public static bool HasApiKey(Model model) => model.ApiKey.Length > 0;

                public static string Trim(string name) => name.Trim();

                public static DateTime WeekEnd(Plan plan) => plan.WeekStart.AddDays(6);

                public static DateTime WeekStart(PlanDto plan) => plan.WeekEnd.AddDays(-6);
            }

            [MapsTo(typeof(PlanDto))]
            public class Plan
            {
                public int Id { get; set; }

                [MapWith(typeof(Compute), nameof(Compute.WeekStart))]
                public DateTime WeekStart { get; set; }
            }

            public class PlanDto
            {
                public int Id { get; set; }

                [MapWith(typeof(Compute), nameof(Compute.WeekEnd))]
                public DateTime WeekEnd { get; set; }
            }

            [MapsTo(typeof(Favourite), Inputs = new[] { nameof(Favourite.UserName), nameof(Favourite.Count), nameof(Favourite.Event), "Item1" })]
            public class FavouriteEntity
            {
                public int Id { get; set; }
                public List<Plan> Plans { get; set; } = new();
            }

            public class Favourite
            {
                public int Id { get; set; }
                public string UserName { get; set; } = "";
                public int Count { get; set; }
                public DateTime? Event { get; set; }
                public int Item1 { get; init; }
                public List<PlanDto> Plans { get; set; } = new();
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var reply = new Model { Name = " gpt ", ApiKey = "k" }.ToModelReply();
                if (reply != new ModelReply("gpt", true) || new Model().ToModelReply().HasApiKey) return "computed on the assembly lost";

                var plan = new Plan { Id = 1, WeekStart = new DateTime(2026, 12, 7) };
                var dto = plan.ToPlanDto();
                if (dto.WeekEnd != new DateTime(2026, 12, 13) || dto.ToPlan().WeekStart != plan.WeekStart) return "computed value lost";
                if (new[] { plan }.AsQueryable().ProjectToPlanDto().Single().WeekEnd != dto.WeekEnd) return "computed value not projected";

                if (new Book { Id = 2 }.ToBookReply(5, null) != new BookReply(2, 5, null)) return "inputs not passed to the constructor";

                var entity = new FavouriteEntity { Id = 3, Plans = { plan } };
                var favourite = entity.ToFavourite("Ann", 4, plan.WeekStart, 6);
                if (favourite.Id != 3 || favourite.UserName != "Ann" || favourite.Count != 4 || favourite.Event != plan.WeekStart || favourite.Item1 != 6) return "inputs lost";
                if (favourite.ToFavouriteEntity().Id != 3) return "way back lost";

                entity.ToFavourite(favourite, "Bo", 1, null, 9);
                if (favourite.UserName != "Bo" || favourite.Count != 1 || favourite.Event is not null || favourite.Item1 != 6) return "update inputs lost";
                if (new[] { entity, entity }.ToFavouriteList("Cy", 2, null, 0).Count(f => f.UserName == "Cy" && f.Count == 2) != 2) return "list inputs lost";
                var projected = new[] { entity }.AsQueryable().ProjectToFavourite("Di", 7, null, 1).Single();
                return projected.UserName == "Di" && projected.Count == 7 && projected.Plans.Single().WeekEnd == dto.WeekEnd ? "ok" : "projection inputs lost";
            }
        }
        """;
}
