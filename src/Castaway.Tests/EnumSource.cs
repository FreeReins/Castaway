namespace Castaway.Tests;

/// <summary>
/// Enums: to a different enum by name (a cast when every name has the same number), to and from <c>string</c>,
/// nullable, in collections, flattened, in update methods and in projections. Kept apart from
/// <see cref="Sources"/>, which refers to it as <c>Sources.Enums</c>.
/// </summary>
internal static class EnumSource
{
    public const string Text = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;
        using Shop;

        namespace Shop
        {
            public enum Status { Draft, Paid, Shipped, Sent = Shipped }

            public enum StatusDto { Shipped = 10, Paid = 20, Draft = 30 }

            [Flags]
            public enum Access { None = 0, Read = 1, Write = 2 }

            [Flags]
            public enum AccessDto : byte { None = 0, Read = 1, Write = 2 }

            public enum Color { Red, Green, @default = 5, Crimson = Red }

            [MapsTo(typeof(OrderDto))]
            public class Order
            {
                public Status Status { get; set; }
                public Status? Previous { get; set; }
                public Access Access { get; set; }
                public Color Color { get; set; }
                public Color? Trim { get; set; }
                public List<Status> History { get; set; } = new List<Status>();
                public List<Color> Palette { get; set; } = new List<Color>();
                public Customer Customer { get; set; } = new Customer();
            }

            public class OrderDto
            {
                public StatusDto Status { get; set; } = StatusDto.Draft;
                public StatusDto? Previous { get; set; }
                public AccessDto Access { get; set; }
                public string Color { get; set; } = "";
                public string? Trim { get; set; }
                public StatusDto[] History { get; set; } = new StatusDto[0];
                public List<string> Palette { get; set; } = new List<string>();
                public Customer Customer { get; set; } = new Customer();
            }

            public class Customer
            {
                public Status Tier { get; set; }
            }

            [MapsTo(typeof(Summary), Direction = MapDirection.To)]
            public class Shipment
            {
                public Order Order { get; set; } = new Order();
            }

            public record Summary(StatusDto OrderStatus, string OrderCustomerTier);
        }

        public static class Check
        {
            public static string Run()
            {
                var order = new Shop.Order
                {
                    Status = Shop.Status.Paid,
                    Previous = Shop.Status.Sent,
                    Access = Shop.Access.Read | Shop.Access.Write,
                    Color = Shop.Color.@default,
                    Trim = Shop.Color.Crimson,
                    History = new List<Shop.Status> { Shop.Status.Draft, Shop.Status.Shipped },
                    Palette = new List<Shop.Color> { Shop.Color.Green, (Shop.Color)9 },
                };
                var dto = order.ToOrderDto();
                if (dto.Status != Shop.StatusDto.Paid || dto.Previous != Shop.StatusDto.Shipped) return "status by name lost";
                if (dto.Access != (Shop.AccessDto.Read | Shop.AccessDto.Write)) return "flags cast lost";
                if (dto.Color != "default" || dto.Trim != "Red") return "names lost: " + dto.Color + "," + dto.Trim;
                if (string.Join(",", dto.History) != "Draft,Shipped" || string.Join(",", dto.Palette) != "Green,9") return "collections lost";

                var back = dto.ToOrder();
                if (back.Status != Shop.Status.Paid || back.Previous != Shop.Status.Shipped || back.Color != Shop.Color.@default) return "way back lost";
                if (back.Trim != Shop.Color.Red || back.Palette[1] != (Shop.Color)9 || back.History[1] != Shop.Status.Shipped) return "way back items lost";

                var empty = new Shop.Order().ToOrderDto();
                if (empty.Previous != null || empty.Trim != null || new Shop.OrderDto { Color = "Red" }.ToOrder().Trim != null) return "null not passed on";

                var parsed = new Shop.OrderDto { Color = "Crimson", Trim = "1" }.ToOrder();
                if (parsed.Color != Shop.Color.Red || parsed.Trim != Shop.Color.Green) return "parse lost";
                if (!Throws<ArgumentException>(() => new Shop.OrderDto { Color = "Blue" }.ToOrder())) return "bad name not rejected";
                if (!Throws<ArgumentOutOfRangeException>(() => new Shop.Order { Status = (Shop.Status)7 }.ToOrderDto())) return "unnamed value not rejected";

                var target = new Shop.Order();
                dto.ToOrder(target);
                if (target.Status != Shop.Status.Paid || target.Color != Shop.Color.@default) return "update lost";

                var projected = new[] { order }.AsQueryable().ProjectToOrderDto().Single();
                if (projected.Status != dto.Status || projected.Previous != dto.Previous || projected.Color != dto.Color || projected.Trim != dto.Trim) return "projection lost";
                if (string.Join(",", projected.History) != "Draft,Shipped" || string.Join(",", projected.Palette) != "Green,9") return "projected collections lost";
                var unprojected = new[] { dto, new Shop.OrderDto { Color = "Red" } }.AsQueryable().ProjectToOrder().ToList();
                if (unprojected[0].Color != Shop.Color.@default || unprojected[1].Trim != null) return "projection back lost";

                var summary = new Shop.Shipment { Order = order }.ToSummary();
                return summary.OrderStatus == Shop.StatusDto.Paid && summary.OrderCustomerTier == "Draft" ? "ok" : "flattened enum lost";
            }

            private static bool Throws<T>(Action action) where T : Exception
            {
                try
                {
                    action();
                    return false;
                }
                catch (T)
                {
                    return true;
                }
            }
        }
        """;
}
