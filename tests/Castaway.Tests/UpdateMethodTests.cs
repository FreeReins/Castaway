namespace Castaway.Tests;

/// <summary>
/// The <c>To&lt;Target&gt;(source, destination)</c> overloads that set the properties of an existing object: both
/// directions, custom names, what they leave alone, and the types that get none.
/// </summary>
public class UpdateMethodTests
{
    [Test]
    public async Task Sets_the_properties_of_an_existing_object_both_ways()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(ProductDto))]
            public class Product
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public List<string> Tags { get; set; } = new();
                public Part? Main { get; set; }
            }

            public class ProductDto
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public List<string> Tags { get; set; } = new();
                public PartDto? Main { get; set; }
            }

            [MapsTo(typeof(PartDto))]
            public class Part
            {
                public int Size { get; set; }
            }

            public class PartDto
            {
                public int Size { get; set; }
            }

            public static class Check
            {
                public static string Run()
                {
                    var request = new ProductDto { Id = 7, Name = "new", Tags = new() { "a" }, Main = new PartDto { Size = 3 } };
                    var entity = new Product { Id = 1, Name = "old", Main = null };
                    var tracked = entity;
                    request.ToProduct(entity);
                    if (!ReferenceEquals(entity, tracked) || entity.Id != 7 || entity.Name != "new" || entity.Main?.Size != 3)
                    {
                        return "not updated";
                    }

                    if (ReferenceEquals(entity.Tags, request.Tags) || entity.Tags[0] != "a")
                    {
                        return "list shared";
                    }

                    var dto = new ProductDto { Main = new PartDto() };
                    entity.Main = null;
                    entity.ToProductDto(dto);
                    return dto.Id == 7 && dto.Main is null ? "ok" : "not updated back";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Leaves_init_and_constructor_only_properties_as_they_are()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(Entity))]
            public class Request
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public string Code { get; set; } = "";
                public string[] Tags { get; set; } = new string[0];
                public int Version { get; set; }
            }

            public class Entity
            {
                public Entity(string code, IEnumerable<string> tags, int version)
                {
                    Code = code;
                    Tags = new List<string>(tags);
                    Version = version;
                }

                public int Id { get; init; }
                public string Name { get; set; } = "";
                public string Code { get; }
                public List<string> Tags { get; set; }
                public int Version { get; set; }
            }

            public static class Check
            {
                public static string Run()
                {
                    var entity = new Entity("old", new[] { "x" }, 1) { Id = 1, Name = "old" };
                    new Request { Id = 2, Name = "new", Code = "new", Tags = new[] { "y" }, Version = 2 }.ToEntity(entity);
                    var got = $"{entity.Id} {entity.Name} {entity.Code} {entity.Tags[0]} {entity.Version}";
                    return got == "1 new old x 2" ? "ok" : got;
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Writes_none_for_structs_or_records_of_init_properties()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(Point))]
            [MapsTo(typeof(PointRecord))]
            public class PointEntity
            {
                public int X { get; set; }
            }

            public struct Point
            {
                public int X { get; set; }
            }

            public record PointRecord(int X);
            """);

        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("ToPointEntity(this global::Point source, global::PointEntity destination)");
        await Assert.That(run.MappingText).Contains("ToPointEntity(this global::PointRecord source, global::PointEntity destination)");
        await Assert.That(run.MappingText).DoesNotContain("global::Point destination");
        await Assert.That(run.MappingText).DoesNotContain("global::PointRecord destination");
    }

    [Test]
    public async Task Follows_custom_names_flattening_and_converters()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using Castaway;

            [MapsTo(typeof(OrderDto), ToMethod = "Publish", Direction = MapDirection.To)]
            public class Order
            {
                public Customer? Customer { get; set; }

                [MapWith(typeof(Conv), nameof(Conv.Twice))]
                public int Total { get; set; }
            }

            public class Customer
            {
                public string Name { get; set; } = "";
            }

            public class OrderDto
            {
                public string? CustomerName { get; set; }
                public int Total { get; set; }
            }

            public static class Conv
            {
                public static int Twice(int value) => value * 2;
            }

            public static class Check
            {
                public static string Run()
                {
                    var dto = new OrderDto { CustomerName = "old" };
                    new Order { Customer = new Customer { Name = "Ann" }, Total = 4 }.Publish(dto);
                    if (dto.CustomerName != "Ann" || dto.Total != 8)
                    {
                        return "not updated";
                    }

                    new Order().Publish(dto);
                    return dto.CustomerName is null ? "ok" : "null customer not passed on";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Leaves_out_the_update_method_of_a_duplicate_too()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(B), ToMethod = "Map", Direction = MapDirection.To)]
            [MapsTo(typeof(C), ToMethod = "Map", Direction = MapDirection.To)]
            public class A
            {
                public int X { get; set; }
            }

            public class B
            {
                public int X { get; set; }
            }

            public class C
            {
                public int X { get; set; }
            }
            """);

        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST010"]);
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Map(this global::A source, global::B destination)");
        await Assert.That(run.MappingText).DoesNotContain("global::C destination");
    }
}
