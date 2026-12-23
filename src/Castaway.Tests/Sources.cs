namespace Castaway.Tests;

/// <summary>
/// One small program per feature. Each has a <c>Check.Run()</c> that maps both ways and returns "ok", or what
/// went wrong. The output tests compare what the generator writes for them with the files in Expected/.
/// </summary>
internal static class Sources
{
    public const string SameNames = """
        using System;
        using Castaway;

        namespace Shop
        {
            public enum Status { Open, Closed }

            [MapsTo(typeof(Customer))]
            public class CustomerEntity
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public string? Email { get; set; }
                public decimal Balance { get; set; }
                public DateTime Created { get; set; }
                public Status Status { get; set; }
                public Guid? Token { get; set; }
                public string Computed => Name + "!";
            }

            public class Customer
            {
                public int Id { get; init; }
                public required string Name { get; init; }
                public string? Email { get; init; }
                public decimal Balance { get; init; }
                public DateTime Created { get; init; }
                public Status Status { get; init; }
                public Guid? Token { get; init; }
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var entity = new Shop.CustomerEntity { Id = 7, Name = "Ann", Email = null, Balance = 1.5m, Created = new DateTime(2026, 1, 2), Status = Shop.Status.Closed, Token = Guid.NewGuid() };
                var contract = Shop.CustomerEntityMapping.ToCustomer(entity);
                var back = Shop.CustomerEntityMapping.ToCustomerEntity(contract);
                return back.Id == 7 && back.Name == "Ann" && back.Email == null && back.Balance == 1.5m
                    && back.Created == entity.Created && back.Status == Shop.Status.Closed && back.Token == entity.Token
                    ? "ok" : "values lost";
            }
        }
        """;

    public const string Names = """
        using Castaway;

        using Names;

        [assembly: MapperDefaults(ToMethod = "ToContract", FromMethod = "ToEntity")]

        namespace Names
        {
            [MapsTo(typeof(Tag))]
            internal class TagEntity
            {
                public string Text { get; set; } = "";
            }

            public class Tag
            {
                public string Text { get; set; } = "";
            }

            [MapsTo(typeof(Note), ToMethod = "Publish", FromMethod = "Unpublish")]
            public class NoteEntity
            {
                public string Text { get; set; } = "";
            }

            public class Note
            {
                public string Text { get; set; } = "";
            }

            [MapsTo(typeof(Summary), Direction = MapDirection.To)]
            public class Report
            {
                public string Title { get; set; } = "";
                public string Body => "";
            }

            public class Summary
            {
                public string Title { get; set; } = "";
                public Summary(int unused) { }
                public Summary() { }
            }

            [MapsTo(typeof(Draft), Direction = MapDirection.From)]
            public class Page
            {
                public string Title { get; set; } = "";
            }

            public class Draft
            {
                public string Title { get; set; } = "";
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var tag = new Names.TagEntity { Text = "a" }.ToContract().ToEntity();
                var note = new Names.NoteEntity { Text = "b" }.Publish().Unpublish();
                var summary = new Names.Report { Title = "c" }.ToContract();
                var page = new Names.Draft { Title = "d" }.ToEntity();
                return tag.Text + note.Text + summary.Title + page.Title == "abcd" ? "ok" : "values lost";
            }
        }
        """;

    public const string Collections = """
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;

        namespace Lists
        {
            [MapsTo(typeof(Bag))]
            public class BagEntity
            {
                public List<string> Words { get; set; } = new();
                public int[] Numbers { get; set; } = [];
                public IReadOnlyList<long> Longs { get; set; } = [];
                public List<int> ToArray { get; set; } = new();
                public HashSet<string> Set { get; set; } = new();
                public IEnumerable<double> Lazy { get; set; } = [];
                public List<string>? Maybe { get; set; }
                public List<string?> Holes { get; set; } = new();
            }

            public class Bag
            {
                public List<string> Words { get; set; } = new();
                public int[] Numbers { get; set; } = [];
                public IReadOnlyList<long> Longs { get; set; } = [];
                public int[] ToArray { get; set; } = [];
                public ISet<string> Set { get; set; } = new HashSet<string>();
                public IReadOnlyCollection<double> Lazy { get; set; } = [];
                public IList<string>? Maybe { get; set; }
                public List<string?> Holes { get; set; } = new();
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var e = new Lists.BagEntity
                {
                    Words = ["a", "b"], Numbers = [1, 2], Longs = new List<long> { 3 }, ToArray = [4, 5],
                    Set = ["x"], Lazy = Enumerable.Range(0, 3).Select(i => (double)i), Maybe = null, Holes = ["h", null],
                };
                var c = Lists.BagEntityMapping.ToBag(e);
                if (ReferenceEquals(c.Words, e.Words) || ReferenceEquals(c.Numbers, e.Numbers) || ReferenceEquals(c.Longs, e.Longs) || ReferenceEquals(c.Set, e.Set) || ReferenceEquals(c.Holes, e.Holes))
                {
                    return "a collection is shared";
                }

                var back = Lists.BagEntityMapping.ToBagEntity(c);
                if (ReferenceEquals(back.Words, c.Words) || ReferenceEquals(back.Numbers, c.Numbers))
                {
                    return "a collection is shared on the way back";
                }

                var ok = back.Words.SequenceEqual(["a", "b"]) && back.Numbers.SequenceEqual([1, 2]) && back.Longs.SequenceEqual([3L])
                    && back.ToArray.SequenceEqual([4, 5]) && back.Set.SetEquals(["x"]) && back.Lazy.SequenceEqual([0d, 1, 2])
                    && back.Maybe == null && back.Holes.SequenceEqual(["h", null]);
                c.Maybe = new List<string> { "m" };
                ok &= Lists.BagEntityMapping.ToBagEntity(c).Maybe!.SequenceEqual(["m"]);
                return ok ? "ok" : "values lost";
            }
        }
        """;

    public const string Nested = """
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;

        namespace Orders
        {
            [MapsTo(typeof(Order))]
            public class OrderEntity
            {
                public int Id { get; set; }
                public CustomerEntity Customer { get; set; } = new();
                public CustomerEntity? Backup { get; set; }
                public List<LineEntity> Lines { get; set; } = new();
                public LineEntity[] Extra { get; set; } = [];
                public IReadOnlyList<LineEntity> Indexed { get; set; } = [];
                public IEnumerable<LineEntity> Lazy { get; set; } = [];
                public ICollection<LineEntity> Counted { get; set; } = new List<LineEntity>();
                public List<LineEntity>? Optional { get; set; }
                public List<LineEntity?> Holes { get; set; } = new();
            }

            public class Order
            {
                public int Id { get; set; }
                public Customer Customer { get; set; } = new();
                public Customer? Backup { get; set; }
                public IReadOnlyList<Line> Lines { get; set; } = [];
                public List<Line> Extra { get; set; } = new();
                public Line[] Indexed { get; set; } = [];
                public Line[] Lazy { get; set; } = [];
                public HashSet<Line> Counted { get; set; } = new();
                public List<Line>? Optional { get; set; }
                public List<Line?> Holes { get; set; } = new();
            }

            [MapsTo(typeof(Customer))]
            public class CustomerEntity
            {
                public string Name { get; set; } = "";
            }

            public class Customer
            {
                public string Name { get; set; } = "";
            }

            public class LineEntity
            {
                public int Quantity { get; set; }
            }

            [MapsTo(typeof(LineEntity), ToMethod = "ToEntity", FromMethod = "ToLine")]
            public class Line
            {
                public int Quantity { get; set; }
            }
        }

        public static class Check
        {
            public static string Run()
            {
                Orders.LineEntity L(int q) => new() { Quantity = q };
                var e = new Orders.OrderEntity
                {
                    Id = 1, Customer = new() { Name = "Ann" }, Backup = null,
                    Lines = [L(1), L(2)], Extra = [L(3)], Indexed = [L(4)], Lazy = new[] { L(5), L(6) }.Where(_ => true),
                    Counted = new List<Orders.LineEntity> { L(7) }, Optional = null, Holes = [L(8), null],
                };
                var c = Orders.OrderEntityMapping.ToOrder(e);
                if (ReferenceEquals(c.Customer, e.Customer)) return "nested object shared";
                var back = Orders.OrderEntityMapping.ToOrderEntity(c);
                var q = (IEnumerable<Orders.LineEntity> x) => string.Join(",", x.Select(l => l.Quantity));
                var got = $"{back.Id};{back.Customer.Name};{back.Backup == null};{q(back.Lines)};{q(back.Extra)};{q(back.Indexed)};{q(back.Lazy)};{q(back.Counted)};{back.Optional == null};{back.Holes[0]!.Quantity};{back.Holes[1] == null}";
                if (got != "1;Ann;True;1,2;3;4;5,6;7;True;8;True") return got;
                c.Backup = new() { Name = "Bo" };
                c.Optional = [new() { Quantity = 9 }];
                back = Orders.OrderEntityMapping.ToOrderEntity(c);
                return back.Backup!.Name == "Bo" && back.Optional![0].Quantity == 9 ? "ok" : "nullable values lost";
            }
        }
        """;

    public const string Attributes = """
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;

        namespace Recipes
        {
            [MapsTo(typeof(Recipe))]
            public class RecipeEntity
            {
                public int Id { get; set; }
                [MapFrom(nameof(Recipe.Title))]
                public string Name { get; set; } = "";
                [MapIgnore]
                public int RowVersion { get; set; }
                [MapWith(typeof(Converters), nameof(Converters.Split), nameof(Converters.Join))]
                public string Tags { get; set; } = "";
                [MapWith(typeof(Converters), nameof(Converters.Sorted), nameof(Converters.Same))]
                public List<int> Steps { get; set; } = new();
                public string Owner { get; set; } = "";
            }

            public class Recipe
            {
                public int Id { get; set; }
                public string Title { get; set; } = "";
                public List<string> Tags { get; set; } = new();
                public List<int> Steps { get; set; } = new();
                [MapIgnore]
                public string Owner { get; set; } = "";
            }

            internal static class Converters
            {
                public static List<string> Split(string text) => text.Split(',').ToList();
                public static string Join(IEnumerable<string> tags) => string.Join(",", tags);
                public static List<int> Sorted(IEnumerable<int> steps) => steps.OrderBy(s => s).ToList();
                public static List<int> Same(List<int> steps) => steps;
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var e = new Recipes.RecipeEntity { Id = 3, Name = "Soup", RowVersion = 9, Tags = "a,b", Steps = [3, 1, 2], Owner = "me" };
                var c = Recipes.RecipeEntityMapping.ToRecipe(e);
                if (c.Title != "Soup" || c.Owner != "" || string.Join("|", c.Tags) != "a|b" || string.Join("", c.Steps) != "123")
                {
                    return "to: " + c.Title + c.Owner + string.Join("|", c.Tags) + string.Join("", c.Steps);
                }

                var back = Recipes.RecipeEntityMapping.ToRecipeEntity(c);
                return back.Id == 3 && back.Name == "Soup" && back.RowVersion == 0 && back.Tags == "a,b" && back.Owner == "" ? "ok" : "values lost";
            }
        }
        """;

    public const string Shapes = """
        using System.Collections.Generic;
        using Castaway;

        public class Animal
        {
            public string Name { get; set; } = "";
        }

        [MapsTo(typeof(Pet.Card), Direction = MapDirection.To)]
        public class Dog : Animal
        {
            public int Age { get; set; }
            public int Weight { get; set; }
            public Owner? Owner { get; set; }
        }

        public class Owner
        {
            public string Name { get; set; } = "";
        }

        public class Pet
        {
            public class Card
            {
                public string Name { get; set; } = "";
                public long Age { get; set; }
                public long? Weight { get; set; }
                public object? Owner { get; set; }
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var owner = new Owner { Name = "o" };
                var card = DogMapping.ToCard(new Dog { Name = "Rex", Age = 4, Weight = 30, Owner = owner });
                return card.Name == "Rex" && card.Age == 4 && card.Weight == 30 && ReferenceEquals(card.Owner, owner) ? "ok" : "values lost";
            }
        }
        """;

    public const string Constructors = ConstructorSource.Text;

    public const string Flattening = FlatteningSource.Text;

    public const string Enums = EnumSource.Text;

    public const string Conversions = ConversionSource.Text;

    public const string External = ExternalSource.Text;

    public const string Computed = ComputedSource.Text;

    public const string Shared = SharedSource.Text;

    public const string Children = ChildrenSource.Text;

    public const string Paths = PathsSource.Text;

    public const string Values = ValuesSource.Text;

    public const string Ignored = IgnoredSource.Text;

    public const string Access = AccessSource.Text;

    /// <summary>C# 7.3 with no nullable annotations, as in a netstandard2.0 or .NET Framework project.</summary>
    public const string Legacy = """
        using System.Collections.Generic;
        using Castaway;

        namespace Old
        {
            [MapsTo(typeof(ItemDto))]
            public class Item
            {
                public string Name { get; set; }
                public List<string> Tags { get; set; }
                public List<Part> Parts { get; set; }
                public Part Main { get; set; }
            }

            public class ItemDto
            {
                public string Name { get; set; }
                public string[] Tags { get; set; }
                public List<PartDto> Parts { get; set; }
                public PartDto Main { get; set; }
            }

            [MapsTo(typeof(PartDto))]
            public class Part
            {
                public int Size { get; set; }
            }

            public class PartDto
            {
                public PartDto(int size) { Size = size; }
                public int Size { get; }
            }
        }
        """;
}
