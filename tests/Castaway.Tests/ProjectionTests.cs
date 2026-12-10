namespace Castaway.Tests;

/// <summary>
/// The <c>ProjectTo&lt;Target&gt;</c> methods, which select inside an <c>IQueryable</c>: run over objects in memory,
/// and translated to SQL by Entity Framework Core.
/// </summary>
public class ProjectionTests
{
    private const string Shop = """
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;

        [MapsTo(typeof(OrderDto), Direction = MapDirection.To)]
        public class Order
        {
            public int Id { get; set; }
            public Customer Customer { get; set; } = new();
            public Customer? Backup { get; set; }
            public List<Line> Lines { get; set; } = new();

            [MapIgnore]
            public string Secret { get; set; } = "";
        }

        public class Customer
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public Address? Address { get; set; }
        }

        public class Address
        {
            public int Id { get; set; }
            public string City { get; set; } = "";
        }

        [MapsTo(typeof(LineDto))]
        public class Line
        {
            public int Id { get; set; }
            public int Quantity { get; set; }

            [MapWith(typeof(Conv), nameof(Conv.Upper), nameof(Conv.Upper))]
            public string Sku { get; set; } = "";
        }

        public class OrderDto
        {
            public int Id { get; set; }
            public string CustomerName { get; set; } = "";
            public string? CustomerAddressCity { get; set; }
            public string? BackupName { get; set; }
            public LineDto[] Lines { get; set; } = new LineDto[0];
        }

        public record LineDto(int Id, int Quantity, string Sku);

        public static class Conv
        {
            public static string Upper(string value) => value.ToUpperInvariant();
        }
        """;

    [Test]
    public async Task Projects_objects_in_memory()
    {
        await Assert.That(GeneratorHarness.RunCheck(Shop + """
            public static class Check
            {
                public static string Run()
                {
                    var orders = new List<Order>
                    {
                        new Order { Id = 1, Customer = new Customer { Name = "Ann", Address = new Address { City = "Oslo" } }, Lines = { new Line { Id = 5, Quantity = 2, Sku = "ab" } } },
                        new Order { Id = 2, Customer = new Customer { Name = "Bo" }, Backup = new Customer { Name = "Cy" } },
                    };
                    var dtos = orders.AsQueryable().Where(o => o.Id > 0).ProjectToOrderDto().ToList();
                    var a = dtos[0];
                    var b = dtos[1];
                    if (a.CustomerName != "Ann" || a.CustomerAddressCity != "Oslo" || a.BackupName is not null || a.Lines.Single() != new LineDto(5, 2, "AB"))
                    {
                        return "first wrong";
                    }

                    return b.CustomerAddressCity is null && b.BackupName == "Cy" && b.Lines.Length == 0 ? "ok" : "second wrong";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Entity_framework_reads_only_the_columns_it_needs()
    {
        await Assert.That(GeneratorHarness.RunCheck("using Microsoft.Data.Sqlite;\nusing Microsoft.EntityFrameworkCore;\n" + Shop + """
            public class ShopContext : DbContext
            {
                public ShopContext(DbContextOptions<ShopContext> options) : base(options) { }

                public DbSet<Order> Orders => Set<Order>();
            }

            public static class Check
            {
                public static string Run()
                {
                    using var connection = new SqliteConnection("Data Source=:memory:");
                    connection.Open();
                    var options = new DbContextOptionsBuilder<ShopContext>().UseSqlite(connection).Options;
                    using (var db = new ShopContext(options))
                    {
                        db.Database.EnsureCreated();
                        db.Orders.Add(new Order
                        {
                            Customer = new Customer { Name = "Ann", Address = new Address { City = "Oslo" } },
                            Secret = "hidden",
                            Lines = { new Line { Quantity = 2, Sku = "ab" }, new Line { Quantity = 3, Sku = "cd" } },
                        });
                        db.Orders.Add(new Order { Customer = new Customer { Name = "Bo" } });
                        db.SaveChanges();
                    }

                    using (var db = new ShopContext(options))
                    {
                        var query = db.Orders.OrderBy(o => o.Customer.Name).ProjectToOrderDto();
                        var sql = query.ToQueryString();
                        if (sql.Contains("Secret"))
                        {
                            return "selected a column the DTO doesn't need:\n" + sql;
                        }

                        var dtos = query.ToList();
                        var lines = string.Join(",", dtos[0].Lines.OrderBy(l => l.Id).Select(l => l.Sku + l.Quantity));
                        return dtos.Count == 2 && dtos[0].CustomerAddressCity == "Oslo" && lines == "AB2,CD3"
                            && dtos[1].CustomerAddressCity is null && dtos[1].BackupName is null && dtos[1].Lines.Length == 0
                            ? "ok"
                            : $"{dtos.Count} {dtos[0].CustomerAddressCity} {lines} {dtos[1].CustomerAddressCity} {dtos[1].BackupName} {dtos[1].Lines.Length}\n{sql}";
                    }
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Entity_framework_converts_enums_in_the_query()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System.Linq;
            using Castaway;
            using Microsoft.Data.Sqlite;
            using Microsoft.EntityFrameworkCore;

            public enum Status { Draft, Paid }
            public enum StatusDto { Paid = 10, Draft = 20 }

            [MapsTo(typeof(TicketDto), Direction = MapDirection.To)]
            public class Ticket
            {
                [MapIgnore]
                public int Id { get; set; }
                public Status Status { get; set; }
                public Status? Previous { get; set; }
                public string Kind { get; set; } = "";
            }

            public class TicketDto
            {
                public StatusDto Status { get; set; }
                public string? Previous { get; set; }
                public Status Kind { get; set; }
            }

            public class TicketContext : DbContext
            {
                public TicketContext(DbContextOptions<TicketContext> options) : base(options) { }

                public DbSet<Ticket> Tickets => Set<Ticket>();
            }

            public static class Check
            {
                public static string Run()
                {
                    using var connection = new SqliteConnection("Data Source=:memory:");
                    connection.Open();
                    var options = new DbContextOptionsBuilder<TicketContext>().UseSqlite(connection).Options;
                    using var db = new TicketContext(options);
                    db.Database.EnsureCreated();
                    db.Tickets.Add(new Ticket { Status = Status.Paid, Previous = Status.Draft, Kind = "Paid" });
                    db.Tickets.Add(new Ticket { Status = Status.Draft, Kind = "Draft" });
                    db.SaveChanges();

                    var filtered = db.Tickets.ProjectToTicketDto().Where(t => t.Status == StatusDto.Paid);
                    var sql = filtered.ToQueryString();
                    if (!sql.Contains("CASE"))
                    {
                        return "enum not converted in the query:\n" + sql;
                    }

                    var paid = filtered.Single();
                    var all = db.Tickets.OrderBy(t => t.Id).ProjectToTicketDto().ToList();
                    return paid.Previous == "Draft" && paid.Kind == Status.Paid && all[1].Status == StatusDto.Draft && all[1].Previous is null
                        ? "ok"
                        : $"{paid.Status} {paid.Previous} {paid.Kind} {all[1].Status} {all[1].Previous}\n{sql}";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Entity_framework_runs_built_in_conversions()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System;
            using System.Linq;
            using Castaway;
            using Microsoft.Data.Sqlite;
            using Microsoft.EntityFrameworkCore;

            [MapsTo(typeof(ReadingDto), Direction = MapDirection.To)]
            public class Reading
            {
                [MapIgnore]
                public int Id { get; set; }
                public decimal Value { get; set; }
                public int? Count { get; set; }
                public string Code { get; set; } = "";
                public DateTime Taken { get; set; }
            }

            public class ReadingDto
            {
                public string Value { get; set; } = "";
                public string? Count { get; set; }
                public int Code { get; set; }
                public DateOnly Taken { get; set; }
            }

            public class ReadingContext : DbContext
            {
                public ReadingContext(DbContextOptions<ReadingContext> options) : base(options) { }

                public DbSet<Reading> Readings => Set<Reading>();
            }

            public static class Check
            {
                public static string Run()
                {
                    using var connection = new SqliteConnection("Data Source=:memory:");
                    connection.Open();
                    var options = new DbContextOptionsBuilder<ReadingContext>().UseSqlite(connection).Options;
                    using var db = new ReadingContext(options);
                    db.Database.EnsureCreated();
                    db.Readings.Add(new Reading { Value = 1.5m, Count = 3, Code = "42", Taken = new DateTime(2026, 12, 10, 18, 30, 0) });
                    db.Readings.Add(new Reading { Value = 2m, Code = "7", Taken = new DateTime(2027, 1, 1) });
                    db.SaveChanges();

                    var all = db.Readings.OrderBy(r => r.Id).ProjectToReadingDto().ToList();
                    return all[0].Value == "1.5" && all[0].Count == "3" && all[0].Code == 42 && all[0].Taken == new DateOnly(2026, 12, 10)
                        && all[1].Count is null && all[1].Code == 7
                        ? "ok"
                        : $"{all[0].Value} {all[0].Count} {all[0].Code} {all[0].Taken} {all[1].Count}";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Leaves_out_projections_of_types_that_contain_themselves()
    {
        var run = GeneratorHarness.Run("""
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(NodeDto))]
            public class Node
            {
                public string Name { get; set; } = "";
                public List<Node> Children { get; set; } = new();
            }

            public class NodeDto
            {
                public string Name { get; set; } = "";
                public List<NodeDto> Children { get; set; } = new();
            }

            [MapsTo(typeof(LeafDto))]
            public class Leaf
            {
                public string Name { get; set; } = "";
            }

            public class LeafDto
            {
                public string Name { get; set; } = "";
            }
            """);

        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.Output.SyntaxTrees.Any(t => t.ToString().Contains("ProjectToNodeDto"))).IsFalse();
        await Assert.That(run.Output.SyntaxTrees.Any(t => t.ToString().Contains("ProjectToLeafDto("))).IsTrue();
    }
}
