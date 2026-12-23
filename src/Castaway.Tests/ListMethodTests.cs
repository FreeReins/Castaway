namespace Castaway.Tests;

/// <summary>
/// The <c>To&lt;Target&gt;List</c> methods that map a whole collection: every shape of source, both directions,
/// custom method names, and mappings whose single-item methods clash.
/// </summary>
public class ListMethodTests
{
    [Test]
    public async Task Maps_lists_arrays_sets_and_lazy_sequences_in_order_both_ways()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System.Collections.Generic;
            using System.Linq;
            using Castaway;

            [MapsTo(typeof(ItemDto))]
            public class Item
            {
                public int X { get; set; }
            }

            public class ItemDto
            {
                public int X { get; set; }
            }

            public static class Check
            {
                public static string Run()
                {
                    var list = new List<Item> { new() { X = 1 }, new() { X = 2 }, new() { X = 3 } };
                    var sources = new IEnumerable<Item>[]
                    {
                        list,
                        list.ToArray(),
                        new HashSet<Item>(list),
                        list.AsReadOnly(),
                        Yield(list),
                        new List<Item>(),
                        new Item[0],
                        Yield(new List<Item>()),
                    };

                    var got = string.Join(";", sources.Select(items => string.Join(",", items.ToItemDtoList().Select(i => i.X))));
                    if (got != "1,2,3;1,2,3;1,2,3;1,2,3;1,2,3;;;")
                    {
                        return got;
                    }

                    List<ItemDto> dtos = list.ToItemDtoList();
                    List<Item> back = dtos.ToItemList();
                    if (ReferenceEquals(back, list) || back.Count != 3 || ReferenceEquals(back[0], list[0]))
                    {
                        return "not copied";
                    }

                    return string.Join(",", back.Select(i => i.X)) == "1,2,3" ? "ok" : "lost on the way back";
                }

                private static IEnumerable<Item> Yield(List<Item> items)
                {
                    foreach (var item in items)
                    {
                        yield return item;
                    }
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Follows_custom_method_names()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System.Collections.Generic;
            using Castaway;

            [assembly: MapperDefaults(ToMethod = "ToContract", FromMethod = "ToEntity")]

            [MapsTo(typeof(B))]
            public class A
            {
                public int X { get; set; }
            }

            [MapsTo(typeof(D), ToMethod = "Publish", FromMethod = "Unpublish")]
            public class C
            {
                public int X { get; set; }
            }

            public class B
            {
                public int X { get; set; }
            }

            public class D
            {
                public int X { get; set; }
            }

            public static class Check
            {
                public static string Run()
                {
                    var a = new List<A> { new() { X = 1 } }.ToContractList().ToEntityList();
                    var c = new[] { new C { X = 2 } }.PublishList().UnpublishList();
                    return a[0].X == 1 && c[0].X == 2 ? "ok" : "wrong values";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Leaves_out_the_list_method_of_a_duplicate_too()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(B), ToMethod = "Map")]
            [MapsTo(typeof(C), ToMethod = "Map", Direction = MapDirection.To)]
            public class A
            {
            }

            public class B
            {
            }

            public class C
            {
            }
            """);

        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST010"]);
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("MapList(this global::System.Collections.Generic.IEnumerable<global::A> source)");
        await Assert.That(run.MappingText).Contains("ToAList(this global::System.Collections.Generic.IEnumerable<global::B> source)");
        await Assert.That(run.MappingText).DoesNotContain("List<global::C>");
    }

    [Test]
    public async Task Shares_helpers_with_a_collection_property_of_the_same_type()
    {
        var run = GeneratorHarness.Run("""
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(NodeDto), Direction = MapDirection.To)]
            public class Node
            {
                public List<Node> Children { get; set; } = new();
            }

            public class NodeDto
            {
                public List<NodeDto> Children { get; set; } = new();
            }
            """);

        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Children = MapCollection1(source.Children),");
        await Assert.That(run.MappingText).Contains("return MapCollection1(list);");
        await Assert.That(run.MappingText).DoesNotContain("MapCollection4");
    }
}
