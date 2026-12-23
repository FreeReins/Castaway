namespace Castaway.Tests;

/// <summary>
/// Types created through a constructor: positional records, a class with get-only properties, and a parameter with
/// no property of its own. Kept apart from <see cref="Sources"/>, which refers to it as <c>Sources.Constructors</c>.
/// </summary>
internal static class ConstructorSource
{
    public const string Text = """
        using System.Collections.Generic;
        using Castaway;

        namespace Shop
        {
            [MapsTo(typeof(OrderDto))]
            public class Order
            {
                public int Id { get; set; }
                public string Customer { get; set; } = "";
                public string? Note { get; set; }
                public Line Main { get; set; } = new Line();
                public List<Line> Lines { get; set; } = new List<Line>();
                public List<string> Tags { get; set; } = new List<string>();

                [MapWith(typeof(Money), nameof(Money.ToCents), nameof(Money.FromCents))]
                public decimal Total { get; set; }

                public Address Address { get; set; } = new Address("", "");
            }

            public record OrderDto(
                int Id,
                [property: MapFrom(nameof(Order.Customer))] string Buyer,
                LineDto Main,
                IReadOnlyList<LineDto> Lines,
                string[] Tags,
                long Total,
                AddressDto Address)
            {
                public string? Note { get; init; }
            }

            [MapsTo(typeof(LineDto))]
            public class Line
            {
                public string Sku { get; set; } = "";
                public int Quantity { get; set; }
            }

            public record LineDto(string Sku, int Quantity);

            [MapsTo(typeof(AddressDto))]
            [MapsTo(typeof(AddressLabel), Direction = MapDirection.To)]
            public class Address
            {
                public Address(string street, string city)
                {
                    Street = street;
                    City = city;
                }

                public string Street { get; }
                public string City { get; }
            }

            public record AddressDto(string Street, string City);

            public class AddressLabel
            {
                public AddressLabel(string street, string city) => Text = street + ", " + city;

                public string Text { get; }
            }

            [MapsTo(typeof(PointDto))]
            public record Point(int X, int Y);

            public record PointDto(int X, int Y);

            public static class Money
            {
                public static long ToCents(decimal value) => (long)(value * 100);

                public static decimal FromCents(long cents) => cents / 100m;
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var order = new Shop.Order
                {
                    Id = 3,
                    Customer = "Ann",
                    Note = "ring twice",
                    Main = new Shop.Line { Sku = "A1", Quantity = 2 },
                    Lines = new List<Shop.Line> { new Shop.Line { Sku = "B2", Quantity = 5 } },
                    Tags = new List<string> { "gift" },
                    Total = 12.5m,
                    Address = new Shop.Address("1 Main St", "Springfield"),
                };

                var dto = Shop.OrderMapping.ToOrderDto(order);
                if (dto.Id != 3 || dto.Buyer != "Ann" || dto.Note != "ring twice" || dto.Total != 1250
                    || dto.Main.Sku != "A1" || dto.Lines[0].Quantity != 5 || dto.Tags[0] != "gift"
                    || dto.Address.City != "Springfield")
                {
                    return "values lost on the way to the record";
                }

                var back = Shop.OrderMapping.ToOrder(dto);
                if (back.Customer != "Ann" || back.Total != 12.5m || back.Main.Quantity != 2 || back.Lines[0].Sku != "B2"
                    || back.Address.Street != "1 Main St" || back.Address.City != "Springfield" || back.Note != "ring twice")
                {
                    return "values lost on the way back";
                }

                if (ReferenceEquals(back.Tags, order.Tags) || back.Tags[0] != "gift")
                {
                    return "tags shared";
                }

                if (Shop.AddressMapping.ToAddressLabel(order.Address).Text != "1 Main St, Springfield")
                {
                    return "label wrong";
                }

                var point = Shop.PointMapping.ToPoint(Shop.PointMapping.ToPointDto(new Shop.Point(4, 5)));
                return point == new Shop.Point(4, 5) ? "ok" : "point lost";
            }
        }
        """;
}
