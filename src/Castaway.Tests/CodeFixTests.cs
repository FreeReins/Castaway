using Castaway.CodeFixes;

namespace Castaway.Tests;

/// <summary>
/// The quick fixes for CAST001 and CAST014 (a property with no match): what each offers, what it writes, and that
/// the generator has nothing left to report. <see cref="CodeFixEditTests"/> has the others.
/// </summary>
public class CodeFixTests
{
    private const string MapsToB = """
        using Castaway;

        [MapsTo(typeof(B))]
        public class A
        {
            public int Id { get; set; }
        }
        """;

    [Test]
    public async Task Marks_a_property_MapIgnore_below_its_comment_and_above_its_attributes()
    {
        var (files, remaining) = await FixHarness.Apply(new MapIgnoreFix(), "CAST001", "Mark Extra [MapIgnore]", """
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                public int Id { get; set; }

                /// <summary>Only A has it.</summary>
                [System.Obsolete]
                public int Extra { get; set; }
            }
            """, "public class B { public int Id { get; set; } }");
        await Assert.That(files[0]).IsEqualTo("""
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                public int Id { get; set; }

                /// <summary>Only A has it.</summary>
                [MapIgnore]
                [System.Obsolete]
                public int Extra { get; set; }
            }
            """);
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    public async Task Adds_using_Castaway_to_a_file_without_it_when_marking_MapIgnore()
    {
        var (files, remaining) = await FixHarness.Apply(new MapIgnoreFix(), "CAST001", "Mark Other [MapIgnore]", MapsToB, """
            public class B
            {
                public int Id { get; set; }
                public int Other { get; set; }
            }
            """);
        await Assert.That(files[1]).IsEqualTo("""
            using Castaway;

            public class B
            {
                public int Id { get; set; }
                [MapIgnore]
                public int Other { get; set; }
            }
            """);
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    public async Task Adds_the_property_to_the_other_type_after_its_properties_with_the_same_starting_value()
    {
        var (files, remaining) = await FixHarness.Apply(new AddPropertyFix(), "CAST001", "Add Tags to B", """
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                public int Id { get; set; }
                public List<string> Tags { get; set; } = new();
            }
            """, """
            public class B
            {
                private int count;

                public int Id { get; set; }

                public int Count() => count;
            }
            """);
        await Assert.That(files[1]).IsEqualTo("""
            using System.Collections.Generic;

            public class B
            {
                private int count;

                public int Id { get; set; }
                public List<string> Tags { get; set; } = new();

                public int Count() => count;
            }
            """);
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    public async Task Adds_a_property_to_the_type_mapped_from_and_gives_a_record_with_no_body_one()
    {
        var (files, remaining) = await FixHarness.Apply(new AddPropertyFix(), "CAST001", "Add Name to A", """
            using Castaway;

            [MapsTo(typeof(B))]
            public record A(int Id);
            """, """
            public class B
            {
                public int Id { get; set; }
                public string? Name { get; set; }
            }
            """);
        await Assert.That(files[0]).IsEqualTo("""
            using Castaway;

            [MapsTo(typeof(B))]
            public record A(int Id)
            {
                public string? Name { get; set; }
            }
            """);
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    public async Task Adds_the_property_a_constructor_parameter_needs()
    {
        var (files, remaining) = await FixHarness.Apply(new AddPropertyFix(), "CAST014", "Add Code to A", """
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public int Id { get; set; }
            }
            """, """
            public class B
            {
                public B(int id, string code) { Id = id; Code = code; }

                public int Id { get; }
                public string Code { get; }
            }
            """);
        await Assert.That(files[0]).IsEqualTo("""
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public int Id { get; set; }
                public string Code { get; set; } = null!;
            }
            """);
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    public async Task Leaves_out_a_starting_value_the_other_type_cant_read_and_escapes_a_keyword()
    {
        var (files, remaining) = await FixHarness.Apply(new AddPropertyFix(), "CAST001", "Add class to B", """
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                private const string Default = "x";

                public string @class { get; set; } = Default;
            }
            """, """
            public class B
            {
            }
            """);
        await Assert.That(files[1]).IsEqualTo("""
            public class B
            {
                public string @class { get; set; } = null!;
            }
            """);
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    public async Task Offers_only_MapIgnore_when_the_other_type_isnt_in_source()
    {
        var titles = await FixHarness.Titles(new AddPropertyFix(), "CAST001", """
            using Castaway;

            [assembly: MapsTo(typeof(A), typeof(System.Collections.DictionaryEntry))]

            public class A
            {
                public object Key { get; set; } = "";
                public object? Value { get; set; }
                public int Extra { get; set; }
            }
            """);
        await Assert.That(titles).IsEmpty();
        await Assert.That(await FixHarness.Titles(new MapIgnoreFix(), "CAST001", """
            using Castaway;

            [assembly: MapsTo(typeof(A), typeof(System.Collections.DictionaryEntry))]

            public class A
            {
                public object Key { get; set; } = "";
                public object? Value { get; set; }
                public int Extra { get; set; }
            }
            """)).IsEquivalentTo(["Mark Extra [MapIgnore]"]);
    }

    [Test]
    public async Task Offers_nothing_for_a_property_that_isnt_in_source()
    {
        // B inherits HelpLink from a framework type, so the diagnostic points at the attribute, not a property.
        var source = """
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
            }

            public class B : System.Exception
            {
            }
            """;
        await Assert.That(await FixHarness.Titles(new MapIgnoreFix(), "CAST001", source)).IsEmpty();
        await Assert.That(await FixHarness.Titles(new AddPropertyFix(), "CAST001", source)).IsEmpty();
    }
}
