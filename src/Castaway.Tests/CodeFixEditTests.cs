using Castaway.CodeFixes;

namespace Castaway.Tests;

/// <summary>The quick fixes for CAST002 (remove [MapFrom]), CAST016 (add the enum member) and CAST029 (remove required).</summary>
public class CodeFixEditTests
{
    [Test]
    [Arguments("[MapFrom(\"Nope\")]\n    public int Id { get; set; }", "public int Id { get; set; }")]
    [Arguments("[MapFrom(\"Nope\")] public int Id { get; set; }", "public int Id { get; set; }")]
    [Arguments("[System.Obsolete]\n    [MapFrom(\"Nope\")]\n    public int Id { get; set; }", "[System.Obsolete]\n    public int Id { get; set; }")]
    [Arguments("[System.Obsolete, MapFrom(\"Nope\")]\n    public int Id { get; set; }", "[System.Obsolete]\n    public int Id { get; set; }")]
    [Arguments("[Castaway.MapFromAttribute(\"Nope\"), System.Obsolete]\n    public int Id { get; set; }", "[System.Obsolete]\n    public int Id { get; set; }")]
    public async Task Removes_the_MapFrom_that_names_a_missing_property(string before, string after)
    {
        var (files, remaining) = await FixHarness.Apply(new RemoveMapFromFix(), "CAST002", "Remove [MapFrom] from Id", $$"""
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                {{before}}
            }

            public class B { public int Id { get; set; } }
            """);
        await Assert.That(files[0]).IsEqualTo($$"""
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                {{after}}
            }

            public class B { public int Id { get; set; } }
            """);
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    [Arguments("public required int X { get; set; }", "public int X { get; set; }")]
    [Arguments("required public int X { get; set; }", "public int X { get; set; }")]
    [Arguments("[System.Obsolete]\n    required public int X { get; set; }", "[System.Obsolete]\n    public int X { get; set; }")]
    public async Task Removes_required_from_the_property_left_out(string before, string after)
    {
        var source = """
            using Castaway;

            [MapsTo(typeof(B))]
            public class A
            {
                public int Id { get; set; }
                [MapIgnore] public int X { get; set; }
            }

            public class B
            {
                public int Id { get; set; }
                {0}
            }
            """;

        var (files, remaining) = await FixHarness.Apply(new RemoveRequiredFix(), "CAST029", "Remove required from X", source.Replace("{0}", before, StringComparison.Ordinal));
        await Assert.That(files[0]).IsEqualTo(source.Replace("{0}", after, StringComparison.Ordinal));
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    [Arguments("public enum Shade\n{\n    Light,\n    Dark\n}", "public enum Shade\n{\n    Light,\n    Dark,\n    Medium\n}")]
    [Arguments("public enum Shade\n{\n    Light,\n    Dark,\n}", "public enum Shade\n{\n    Light,\n    Dark,\n    Medium,\n}")]
    [Arguments("public enum Shade { Light, Dark }", "public enum Shade { Light, Dark, Medium }")]
    [Arguments("public enum Shade\n{\n    Light,\n    Dark // the last one\n}", "public enum Shade\n{\n    Light,\n    Dark, // the last one\n    Medium\n}")]
    public async Task Adds_the_missing_member_to_the_enum_mapped_to(string before, string after)
    {
        var source = """
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public Tone Tone { get; set; }
            }

            public class B
            {
                public Shade Tone { get; set; }
            }

            public enum Tone { Light, Medium, Dark }

            {0}
            """;
        var (files, remaining) = await FixHarness.Apply(new AddEnumMemberFix(), "CAST016", "Add Medium to Shade", source.Replace("{0}", before, StringComparison.Ordinal));
        await Assert.That(files[0]).IsEqualTo(source.Replace("{0}", after, StringComparison.Ordinal));
        await Assert.That(remaining).IsEmpty();
    }

    [Test]
    public async Task Adds_a_member_to_an_empty_enum_and_none_to_one_not_in_source()
    {
        var (files, remaining) = await FixHarness.Apply(new AddEnumMemberFix(), "CAST016", "Add Light to Shade", """
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A { public Tone Tone { get; set; } }

            public class B { public Shade Tone { get; set; } }

            public enum Tone { Light }

            public enum Shade { }
            """);
        await Assert.That(files[0]).EndsWith("public enum Shade {\n    Light\n}");
        await Assert.That(remaining).IsEmpty();
        await Assert.That(await FixHarness.Titles(new AddEnumMemberFix(), "CAST016", """
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A { public Tone Tone { get; set; } }

            public class B { public System.DayOfWeek Tone { get; set; } }

            public enum Tone { Someday }
            """)).IsEmpty();
    }

    [Test]
    public async Task Gives_an_added_enum_member_a_value_of_its_own()
    {
        var (files, remaining) = await FixHarness.Apply(new AddEnumMemberFix(), "CAST016", "Add Dim to Shade", """
            using Castaway;

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A { public Tone Tone { get; set; } }

            public class B { public Shade Tone { get; set; } }

            public enum Tone { Light, Dim }

            public enum Shade { Dark = 2, Light = 1 }
            """);
        await Assert.That(files[0]).EndsWith("public enum Shade { Dark = 2, Light = 1, Dim = 3 }");
        await Assert.That(remaining).IsEmpty();
    }
}
