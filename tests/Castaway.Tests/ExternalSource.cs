namespace Castaway.Tests;

/// <summary>
/// <c>[assembly: MapsTo(typeof(Source), typeof(Target))]</c> for types that can't have the attribute: plain types
/// standing in for a library's or a generated gRPC client's, a framework type (<c>System.Version</c>), and a type
/// that also has <c>[MapsTo]</c> on its class. Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.External</c>.
/// </summary>
internal static class ExternalSource
{
    public const string Text = """
        using System;
        using System.Collections.Generic;
        using Castaway;
        using App;
        using Vendor;

        [assembly: MapsTo(typeof(OrderReply), typeof(Order))]
        [assembly: MapsTo(typeof(LineReply), typeof(Line), ToMethod = "ToAppLine", FromMethod = "ToLineReply")]
        [assembly: MapsTo(typeof(Customer), typeof(CustomerReply))]
        [assembly: MapsTo(typeof(Version), typeof(VersionInfo), Direction = MapDirection.To)]

        namespace Vendor
        {
            public class OrderReply
            {
                public int Id { get; set; }
                public CustomerReply Customer { get; set; } = new();
                public List<LineReply> Lines { get; set; } = new();
            }

            public class LineReply
            {
                public string Sku { get; set; } = "";
                public int Quantity { get; set; }
            }

            public class CustomerReply
            {
                public string Name { get; set; } = "";
            }
        }

        namespace App
        {
            public class Order
            {
                public int Id { get; set; }
                public Customer Customer { get; set; } = new();
                public Line[] Lines { get; set; } = [];
            }

            public record Line(string Sku, int Quantity);

            [MapsTo(typeof(CustomerView))]
            public class Customer
            {
                public string Name { get; set; } = "";
            }

            public class CustomerView
            {
                public string Name { get; set; } = "";
            }

            public class VersionInfo
            {
                public int Major { get; set; }
                public int Minor { get; set; }
                public int Build { get; set; }
                public int Revision { get; set; }
                public short MajorRevision { get; set; }
                public short MinorRevision { get; set; }
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var reply = new OrderReply
                {
                    Id = 4,
                    Customer = new CustomerReply { Name = "Ann" },
                    Lines = { new LineReply { Sku = "A-1", Quantity = 2 }, new LineReply { Sku = "B-2", Quantity = 5 } },
                };
                var order = reply.ToOrder();
                if (order.Id != 4 || order.Customer.Name != "Ann" || order.Lines.Length != 2 || order.Lines[1] != new Line("B-2", 5))
                {
                    return "order values lost";
                }

                var back = order.ToOrderReply();
                if (back.Id != 4 || back.Customer.Name != "Ann" || back.Lines.Count != 2 || back.Lines[0].Sku != "A-1" || back.Lines[0].Quantity != 2)
                {
                    return "reply values lost";
                }

                if (new LineReply { Sku = "C", Quantity = 1 }.ToAppLine().ToLineReply().Sku != "C" || order.Customer.ToCustomerView().Name != "Ann")
                {
                    return "custom names or class mapping lost";
                }

                var version = new Version(1, 2, 3, 4).ToVersionInfo();
                return version.Major == 1 && version.Minor == 2 && version.Build == 3 && version.Revision == 4 ? "ok" : "version values lost";
            }
        }
        """;
}
