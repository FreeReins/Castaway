namespace Castaway.Tests;

/// <summary>
/// Compiles each feature with its generated code, loads it, and runs its round trip: values survive both ways and
/// collections are copies, never the same instance.
/// </summary>
public class BehaviourTests
{
    [Test]
    [Arguments(nameof(Sources.SameNames))]
    [Arguments(nameof(Sources.Names))]
    [Arguments(nameof(Sources.Collections))]
    [Arguments(nameof(Sources.Nested))]
    [Arguments(nameof(Sources.Attributes))]
    [Arguments(nameof(Sources.Shapes))]
    [Arguments(nameof(Sources.Constructors))]
    [Arguments(nameof(Sources.Flattening))]
    [Arguments(nameof(Sources.Enums))]
    [Arguments(nameof(Sources.Conversions))]
    [Arguments(nameof(Sources.External))]
    [Arguments(nameof(Sources.Computed))]
    [Arguments(nameof(Sources.Shared))]
    [Arguments(nameof(Sources.Children))]
    [Arguments(nameof(Sources.Paths))]
    [Arguments(nameof(Sources.Values))]
    [Arguments(nameof(Sources.Ignored))]
    [Arguments(nameof(Sources.Access))]
    public async Task Round_trips(string name)
    {
        var source = (string)typeof(Sources).GetField(name)!.GetValue(null)!;
        await Assert.That(GeneratorHarness.RunCheck(source)).IsEqualTo("ok");
    }

    [Test]
    public async Task Null_checks_never_call_a_user_defined_equality_operator()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                public Inner? Child { get; set; }
            }

            public class B
            {
                public InnerDto? Child { get; set; }
            }

            [MapsTo(typeof(InnerDto))]
            public class Inner
            {
                public int X { get; set; }

                public static bool operator ==(Inner? a, Inner? b) => throw new System.InvalidOperationException("operator == called");

                public static bool operator !=(Inner? a, Inner? b) => throw new System.InvalidOperationException("operator != called");

                public override bool Equals(object? other) => ReferenceEquals(this, other);

                public override int GetHashCode() => X;
            }

            public class InnerDto
            {
                public int X { get; set; }
            }

            public static class Check
            {
                public static string Run()
                {
                    var full = new A { Child = new Inner { X = 3 } }.ToB();
                    var empty = new A().ToB();
                    return full.Child!.X == 3 && empty.Child is null && empty.ToA().Child is null ? "ok" : "wrong values";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Collections_are_sized_from_their_count_and_empty_arrays_are_shared()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System.Collections.Generic;
            using System.Linq;
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public List<Item> Items { get; set; } = new();
                public IEnumerable<Item> Counted { get; set; } = new List<Item>();
                public IEnumerable<Item> Yielded { get; set; } = new Item[0];
                public IEnumerable<Item> Listed { get; set; } = new Item[0];
                public List<Item> Unique { get; set; } = new();
            }

            public class B
            {
                public IReadOnlyList<ItemDto> Items { get; set; } = new ItemDto[0];
                public ItemDto[] Counted { get; set; } = new ItemDto[0];
                public ItemDto[] Yielded { get; set; } = new ItemDto[0];
                public List<ItemDto> Listed { get; set; } = new();
                public HashSet<ItemDto> Unique { get; set; } = new();
            }

            [MapsTo(typeof(ItemDto), Direction = MapDirection.To)]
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
                    var empty = new A().ToB();
                    if (!ReferenceEquals(empty.Items, System.Array.Empty<ItemDto>())) return "empty array not shared";
                    if (!ReferenceEquals(empty.Counted, System.Array.Empty<ItemDto>())) return "empty counted array not shared";

                    var two = new List<Item> { new() { X = 1 }, new() { X = 2 } };
                    var b = new A { Items = two, Counted = two, Yielded = Yield(), Listed = Yield(), Unique = two }.ToB();
                    var got = string.Join(";", new IEnumerable<ItemDto>[] { b.Items, b.Counted, b.Yielded, b.Listed, b.Unique }
                        .Select(items => string.Join(",", items.Select(i => i.X))));
                    return got == "1,2;1,2;1,2;1,2;1,2" ? "ok" : got;
                }

                private static IEnumerable<Item> Yield()
                {
                    yield return new Item { X = 1 };
                    yield return new Item { X = 2 };
                }
            }
            """)).IsEqualTo("ok");
    }
}
