namespace Castaway.Tests;

/// <summary>
/// Paths in <c>[MapFrom]</c>: columns that hold a nested object's properties, in both directions and in place; a path
/// through two objects that can be null, on the target; a converter; a record's parameter; and two properties that
/// read one value.
/// Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.Paths</c>.
/// </summary>
internal static class PathsSource
{
    public const string Text = """
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;
        using Paths;

        namespace Paths
        {
            [MapsTo(typeof(Settings))]
            public class SettingsEntity
            {
                [MapIgnore]
                public int Id { get; set; } = 1;
                public int Days { get; set; }

                [MapFrom("Words.Breakfast")]
                public List<string> BreakfastWords { get; set; } = new();

                [MapFrom("Words.Snack")]
                public List<string> SnackWords { get; set; } = new();

                [MapFrom("Words.Limits.Most")]
                [MapWith(typeof(Conv), nameof(Conv.Parse), nameof(Conv.Text))]
                public string MostWords { get; set; } = "0";
            }

            public class Settings
            {
                public int Days { get; set; }
                public Words Words { get; set; } = new();

                [MapValue(true)]
                public bool IsSaved { get; set; }
            }

            public class Words
            {
                public List<string> Breakfast { get; set; } = new() { "brunch" };
                public List<string> Snack { get; set; } = new();
                public List<string> Extra { get; set; } = new() { "kept" };
                public Limits Limits { get; set; } = new();
            }

            public class Limits
            {
                public int Most { get; set; }
            }

            public static class Conv
            {
                public static int Parse(string value) => int.Parse(value);

                public static string Text(int value) => value.ToString();
            }

            [MapsTo(typeof(OrderDto), Direction = MapDirection.To)]
            [MapsTo(typeof(OrderRow), Direction = MapDirection.To)]
            public class Order
            {
                public Customer? Customer { get; set; }
            }

            public class Customer
            {
                public string Name { get; set; } = "";
                public Address? Address { get; set; }
            }

            public class Address
            {
                public int Zip { get; set; }
                public List<string> Lines { get; set; } = new();
            }

            public class OrderDto
            {
                [MapFrom("Customer.Name")]
                public string? Buyer { get; set; }

                [MapFrom("Customer.Name")]
                public string? Payer { get; set; }

                [MapFrom("Customer.Address.Lines.Count")]
                public int? LineCount { get; set; }
            }

            public record OrderRow([property: MapFrom("Customer.Address.Zip")] int? Postcode);
        }

        public static class Check
        {
            public static string Run()
            {
                var entity = new SettingsEntity { Days = 3, BreakfastWords = { "eggs" }, SnackWords = { "nuts", "bar" }, MostWords = "9" };
                var settings = entity.ToSettings();
                if (settings.Days != 3 || !settings.IsSaved) return "own values lost";
                if (settings.Words.Breakfast.Single() != "eggs" || settings.Words.Snack.Count != 2 || settings.Words.Limits.Most != 9) return "nested values lost";
                if (ReferenceEquals(settings.Words.Breakfast, entity.BreakfastWords)) return "list shared";

                var back = settings.ToSettingsEntity();
                if (back.Id != 1 || back.BreakfastWords.Single() != "eggs" || back.SnackWords.Count != 2 || back.MostWords != "9") return "way back lost";

                var words = new Words { Extra = { "mine" } };
                var held = new Settings { Words = words };
                entity.ToSettings(held);
                if (!ReferenceEquals(held.Words, words) || words.Extra.Count != 2 || words.Snack.Count != 2 || words.Limits.Most != 9) return "update replaced the nested object";

                var projected = new[] { entity }.AsQueryable().ProjectToSettings().Single();
                if (projected.Words.Breakfast.Single() != "eggs" || projected.Words.Limits.Most != 9) return "projection lost values";

                var order = new Order { Customer = new Customer { Name = "Ann", Address = new Address { Zip = 150, Lines = { "a", "b" } } } };
                var dto = order.ToOrderDto();
                if (dto.Buyer != "Ann" || dto.Payer != "Ann" || dto.LineCount != 2 || order.ToOrderRow().Postcode != 150) return "target paths lost";
                var empty = new Order { Customer = new Customer { Name = "Bo" } };
                return empty.ToOrderDto().LineCount is null && empty.ToOrderRow().Postcode is null && new Order().ToOrderDto().Buyer is null ? "ok" : "null path wrong";
            }
        }
        """;
}
