namespace Castaway.Tests;

/// <summary>
/// Flattening: <c>CustomerName</c> reads <c>Customer.Name</c>, through paths that can be null, into records, from
/// either side of <c>[MapsTo]</c>, and beside a nested mapping that keeps the round trip. Kept apart from
/// <see cref="Sources"/>, which refers to it as <c>Sources.Flattening</c>.
/// </summary>
internal static class FlatteningSource
{
    public const string Text = """
        using Castaway;
        using Shop;

        namespace Shop
        {
            [MapsTo(typeof(AddressDto))]
            public class Address
            {
                public string City { get; set; } = "";
                public int Zip { get; set; }
            }

            public class AddressDto
            {
                public string City { get; set; } = "";
                public int Zip { get; set; }
            }

            [MapsTo(typeof(CustomerDto))]
            public class Customer
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public Address Address { get; set; } = new Address();
            }

            public class CustomerDto
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public AddressDto Address { get; set; } = new AddressDto();
            }

            [MapsTo(typeof(OrderDto), Direction = MapDirection.To)]
            [MapsTo(typeof(OrderSummary), Direction = MapDirection.To)]
            public class Order
            {
                public int Id { get; set; }
                public Customer Customer { get; set; } = new Customer();
                public Customer? Referrer { get; set; }
            }

            public class OrderDto
            {
                public int Id { get; set; }
                public string CustomerName { get; set; } = "";
                public string CustomerAddressCity { get; set; } = "";

                [MapWith(typeof(Codes), nameof(Codes.Zip))]
                public string CustomerAddressZip { get; set; } = "";

                public string? ReferrerName { get; set; }
                public int? ReferrerId { get; set; }
                public CustomerDto? Referrer { get; set; }
                public AddressDto? ReferrerAddress { get; set; }
            }

            public record OrderSummary(int Id, string CustomerName, int? ReferrerAddressZip);

            public static class Codes
            {
                public static string Zip(int zip) => zip.ToString("00000");
            }

            [MapsTo(typeof(Invoice), Direction = MapDirection.From)]
            public class InvoiceDto
            {
                public int Number { get; set; }
                public string CustomerName { get; set; } = "";
            }

            public class Invoice
            {
                public int Number { get; set; }
                public Customer Customer { get; set; } = new Customer();
            }

            [MapsTo(typeof(ShipmentDto))]
            public class Shipment
            {
                public Customer Customer { get; set; } = new Customer();
            }

            public class ShipmentDto
            {
                public CustomerDto Customer { get; set; } = new CustomerDto();
                public string CustomerName { get; set; } = "";
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var ann = new Shop.Customer { Id = 3, Name = "Ann", Address = new Shop.Address { City = "Oslo", Zip = 150 } };
                var dto = new Shop.Order { Id = 1, Customer = ann, Referrer = ann }.ToOrderDto();
                if (dto.CustomerName != "Ann" || dto.CustomerAddressCity != "Oslo" || dto.CustomerAddressZip != "00150") return "flattened values lost";
                if (dto.ReferrerName != "Ann" || dto.ReferrerId != 3 || dto.Referrer!.Name != "Ann" || dto.ReferrerAddress!.City != "Oslo") return "nullable path values lost";

                var alone = new Shop.Order { Id = 2, Customer = ann }.ToOrderDto();
                if (alone.ReferrerName != null || alone.ReferrerId != null || alone.Referrer != null || alone.ReferrerAddress != null) return "null path not passed on";

                var summary = new Shop.Order { Id = 4, Customer = ann, Referrer = ann }.ToOrderSummary();
                if (summary.CustomerName != "Ann" || summary.ReferrerAddressZip != 150) return "record values lost";
                if (new Shop.Order { Customer = ann }.ToOrderSummary().ReferrerAddressZip != null) return "record null path not passed on";

                var invoice = new Shop.Invoice { Number = 9, Customer = ann }.ToInvoiceDto();
                if (invoice.Number != 9 || invoice.CustomerName != "Ann") return "reverse flattening lost";

                var shipment = new Shop.Shipment { Customer = ann }.ToShipmentDto();
                var back = shipment.ToShipment();
                return shipment.CustomerName == "Ann" && back.Customer.Name == "Ann" ? "ok" : "shipment values lost";
            }
        }
        """;
}
