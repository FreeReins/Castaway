namespace Castaway.Tests;

/// <summary>
/// Flattening: <c>CustomerName</c> reads <c>Customer.Name</c>, through paths that can be null, into records, from
/// either side of <c>[MapsTo]</c>, and beside a nested mapping that keeps the round trip. Unflattening rebuilds
/// <c>Customer</c> on the way back: through nested objects and structs, with converters, as a constructor argument,
/// and in place in an update method. Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.Flattening</c>.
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

                public static int ParseZip(string zip) => int.Parse(zip);
            }

            [MapsTo(typeof(Invoice))]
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

            public struct Point
            {
                public int X { get; set; }
                public int Y { get; set; }
            }

            public class Person
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public Address Address { get; set; } = new Address();
                public Point Home { get; set; }
            }

            [MapsTo(typeof(AccountDto))]
            public class Account
            {
                public int Id { get; set; }
                public Person Owner { get; set; } = new Person();
            }

            public class AccountDto
            {
                public int Id { get; set; }
                public string OwnerName { get; set; } = "";
                public string OwnerAddressCity { get; set; } = "";

                [MapWith(typeof(Codes), nameof(Codes.Zip), nameof(Codes.ParseZip))]
                public string OwnerAddressZip { get; set; } = "";

                public int OwnerHomeX { get; set; }
            }

            public record Contract(int Number, Person Owner);

            [MapsTo(typeof(Contract))]
            public class ContractDto
            {
                public int Number { get; set; }
                public string OwnerName { get; set; } = "";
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
                if (invoice.ToInvoice().Customer.Name != "Ann") return "reverse unflattening lost";

                var bob = new Shop.Person { Id = 7, Name = "Bob", Address = new Shop.Address { City = "Rome", Zip = 42 }, Home = new Shop.Point { X = 5, Y = 6 } };
                var account = new Shop.Account { Id = 2, Owner = bob }.ToAccountDto();
                if (account.OwnerAddressZip != "00042" || account.OwnerHomeX != 5) return "account flattening lost";
                var rebuilt = account.ToAccount();
                if (rebuilt.Owner == bob || rebuilt.Owner.Name != "Bob" || rebuilt.Owner.Address.City != "Rome"
                    || rebuilt.Owner.Address.Zip != 42 || rebuilt.Owner.Home.X != 5 || rebuilt.Owner.Id != 0) return "unflattening lost";

                var tracked = new Shop.Account { Owner = bob };
                var address = bob.Address;
                new Shop.AccountDto { Id = 8, OwnerName = "Cy", OwnerAddressCity = "Bonn", OwnerAddressZip = "00053", OwnerHomeX = 9 }.ToAccount(tracked);
                if (tracked.Id != 8 || tracked.Owner != bob || bob.Address != address || bob.Id != 7) return "update replaced objects";
                if (bob.Name != "Cy" || address.City != "Bonn" || address.Zip != 53 || bob.Home.X != 9 || bob.Home.Y != 0) return "update values lost";
                var empty = new Shop.Account { Owner = null! };
                new Shop.AccountDto { OwnerName = "Di", OwnerAddressZip = "1" }.ToAccount(empty);
                if (empty.Owner.Name != "Di") return "null owner not created";

                var contract = new Shop.ContractDto { Number = 4, OwnerName = "Eve" }.ToContract();
                if (contract.Number != 4 || contract.Owner.Name != "Eve" || contract.ToContractDto().OwnerName != "Eve") return "constructor unflattening lost";

                var shipment = new Shop.Shipment { Customer = ann }.ToShipmentDto();
                var back = shipment.ToShipment();
                return shipment.CustomerName == "Ann" && back.Customer.Name == "Ann" ? "ok" : "shipment values lost";
            }
        }
        """;
}
