using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary>
/// The update overloads keep the nested objects and collection items a destination already holds, as Entity
/// Framework needs: matched by key, by position in a list with no key, and replaced when they can't be updated.
/// </summary>
public class InPlaceUpdateTests
{
    private const string Types = """
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using Castaway;

        [MapsTo(typeof(OrderEntity))]
        public class OrderDto
        {
            public CustomerDto? Customer { get; set; }
            public List<LineDto> Lines { get; set; } = new();
            public List<NoteDto> Notes { get; set; } = new();
            public List<TagDto> Tags { get; set; } = new();
            public List<LineDto> Set { get; set; } = new();
            public List<LineDto> Fixed { get; set; } = new();
        }

        public class OrderEntity
        {
            public CustomerEntity? Customer { get; set; }
            public List<LineEntity> Lines { get; set; } = new();
            public List<NoteEntity> Notes { get; set; } = new();
            public List<TagEntity> Tags { get; set; } = new();
            public HashSet<LineEntity> Set { get; set; } = new();
            public ICollection<LineEntity> Fixed { get; set; } = new List<LineEntity>();
        }

        [MapsTo(typeof(CustomerEntity))]
        public class CustomerDto
        {
            public string Name { get; set; } = "";
        }

        public class CustomerEntity
        {
            public string Name { get; set; } = "";
        }

        [MapsTo(typeof(LineEntity))]
        public class LineDto
        {
            public long Id { get; set; }
            public int Quantity { get; set; }
        }

        public abstract class Entity
        {
            public long Id { get; set; }
        }

        public class LineEntity : Entity
        {
            public int Quantity { get; set; }
        }

        [MapsTo(typeof(NoteEntity))]
        public class NoteDto
        {
            public string? Code { get; set; }
            public string Text { get; set; } = "";
        }

        public class NoteEntity
        {
            [Key]
            public string? Code { get; set; }
            public string Text { get; set; } = "";
        }

        [MapsTo(typeof(TagEntity))]
        public class TagDto
        {
            public string Label { get; set; } = "";
        }

        public class TagEntity
        {
            public string Label { get; set; } = "";
        }
        """;

    [Test]
    public async Task Updates_a_nested_object_in_place()
    {
        await Assert.That(GeneratorHarness.RunCheck(Types + """
            public static class Check
            {
                public static string Run()
                {
                    var customer = new CustomerEntity { Name = "old" };
                    var entity = new OrderEntity { Customer = customer };
                    new OrderDto { Customer = new CustomerDto { Name = "new" } }.ToOrderEntity(entity);
                    if (!ReferenceEquals(entity.Customer, customer) || customer.Name != "new")
                    {
                        return "replaced";
                    }

                    new OrderDto().ToOrderEntity(entity);
                    if (entity.Customer is not null)
                    {
                        return "null not passed on";
                    }

                    new OrderDto { Customer = new CustomerDto { Name = "made" } }.ToOrderEntity(entity);
                    return entity.Customer?.Name == "made" ? "ok" : "not created";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Matches_list_items_by_an_inherited_id()
    {
        await Assert.That(GeneratorHarness.RunCheck(Types + """
            public static class Check
            {
                public static string Run()
                {
                    var one = new LineEntity { Id = 1, Quantity = 1 };
                    var two = new LineEntity { Id = 2, Quantity = 2 };
                    var three = new LineEntity { Id = 3, Quantity = 3 };
                    var lines = new List<LineEntity> { one, two, three };
                    var entity = new OrderEntity { Lines = lines };
                    var dto = new OrderDto();
                    dto.Lines.Add(new LineDto { Id = 3, Quantity = 30 });
                    dto.Lines.Add(new LineDto { Id = 0, Quantity = 9 });
                    dto.Lines.Add(new LineDto { Id = 1, Quantity = 10 });
                    dto.ToOrderEntity(entity);
                    if (!ReferenceEquals(entity.Lines, lines) || lines.Count != 3)
                    {
                        return "count " + lines.Count;
                    }

                    var got = $"{lines[0].Id}:{lines[0].Quantity} {lines[1].Id}:{lines[1].Quantity} {lines[2].Id}:{lines[2].Quantity}";
                    var kept = ReferenceEquals(lines[0], one) && ReferenceEquals(lines[1], three);
                    return kept && got == "1:10 3:30 0:9" ? "ok" : got;
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Matches_by_a_string_key_attribute_and_removes_items_without_one()
    {
        await Assert.That(GeneratorHarness.RunCheck(Types + """
            public static class Check
            {
                public static string Run()
                {
                    var a = new NoteEntity { Code = "a", Text = "old" };
                    var entity = new OrderEntity();
                    entity.Notes.Add(new NoteEntity { Code = null, Text = "no key" });
                    entity.Notes.Add(a);
                    entity.Notes.Add(new NoteEntity { Code = "a", Text = "repeated" });
                    var dto = new OrderDto();
                    dto.Notes.Add(new NoteDto { Code = "a", Text = "new" });
                    dto.Notes.Add(new NoteDto { Code = null, Text = "added" });
                    dto.ToOrderEntity(entity);
                    var got = string.Join(",", entity.Notes.ConvertAll(n => n.Code + "=" + n.Text));
                    return ReferenceEquals(entity.Notes[0], a) && got == "a=new,=added" ? "ok" : got;
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Matches_list_items_with_no_key_by_position()
    {
        await Assert.That(GeneratorHarness.RunCheck(Types + """
            public static class Check
            {
                public static string Run()
                {
                    var first = new TagEntity { Label = "x" };
                    var entity = new OrderEntity();
                    entity.Tags.Add(first);
                    entity.Tags.Add(new TagEntity { Label = "y" });
                    entity.Tags.Add(new TagEntity { Label = "z" });
                    var dto = new OrderDto();
                    dto.Tags.Add(new TagDto { Label = "a" });
                    dto.Tags.Add(new TagDto { Label = "b" });
                    dto.ToOrderEntity(entity);
                    var got = string.Join(",", entity.Tags.ConvertAll(t => t.Label));
                    if (!ReferenceEquals(entity.Tags[0], first) || got != "a,b")
                    {
                        return got;
                    }

                    dto.Tags.Add(new TagDto { Label = "c" });
                    dto.ToOrderEntity(entity);
                    return string.Join(",", entity.Tags.ConvertAll(t => t.Label)) == "a,b,c" ? "ok" : "not added";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Updates_sets_and_replaces_read_only_collections()
    {
        await Assert.That(GeneratorHarness.RunCheck(Types + """
            public static class Check
            {
                public static string Run()
                {
                    var kept = new LineEntity { Id = 1 };
                    var fixedLine = new LineEntity { Id = 1 };
                    var array = new[] { fixedLine };
                    var entity = new OrderEntity { Fixed = array };
                    entity.Set.Add(kept);
                    entity.Set.Add(new LineEntity { Id = 2 });
                    var dto = new OrderDto();
                    dto.Set.Add(new LineDto { Id = 1, Quantity = 5 });
                    dto.Fixed.Add(new LineDto { Id = 1, Quantity = 6 });
                    dto.ToOrderEntity(entity);
                    if (entity.Set.Count != 1 || !entity.Set.Contains(kept) || kept.Quantity != 5)
                    {
                        return "set not updated";
                    }

                    return entity.Fixed != array && fixedLine.Quantity == 0 && entity.Fixed.Count == 1 ? "ok" : "array not replaced";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Updates_in_place_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            """
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                public List<ItemA> Keyed { get; set; }
                public IList<ItemA> Plain { get; set; }
                public InnerA Inner { get; set; }
            }

            public class B
            {
                public ICollection<ItemB> Keyed { get; set; }
                public IList<ItemB> Plain { get; set; }
                public InnerB Inner { get; set; }
            }

            [MapsTo(typeof(ItemB))]
            public class ItemA
            {
                public string ItemBId { get; set; }
            }

            public class ItemB
            {
                public string ItemBId { get; set; }
            }

            [MapsTo(typeof(InnerB))]
            public class InnerA
            {
                public int Size { get; set; }
            }

            public class InnerB
            {
                public int Size { get; set; }
            }
            """,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("existing.TryGetValue(item.ItemBId, out var match)");
        await Assert.That(run.MappingText).Contains("destination.Keyed is null || destination.Keyed.IsReadOnly");
        await Assert.That(run.MappingText).Contains("global::InnerAMapping.ToInnerB(source.Inner, destination.Inner);");
    }

    [Test]
    public async Task Compiles_without_warnings_for_nullable_items_matched_by_key()
    {
        var run = GeneratorHarness.Run("""
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public List<ItemA?> Items { get; set; } = new();
                public List<ItemA> Sure { get; set; } = new();
            }

            public class B
            {
                public List<ItemB?> Items { get; set; } = new();
                public List<ItemB?> Sure { get; set; } = new();
            }

            [MapsTo(typeof(ItemB))]
            public class ItemA
            {
                public System.Guid Id { get; set; }
            }

            public class ItemB
            {
                public System.Guid Id { get; set; }
            }
            """);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).Contains("Dictionary<global::System.Guid, global::ItemB>");
        await Assert.That(run.MappingText).Contains("destination.Add(null);");
    }
}
