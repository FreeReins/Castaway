namespace Castaway.Tests;

/// <summary>Types whose generated files or classes would share a name: the generator must never crash on them.</summary>
public class CollisionTests
{
    [Test]
    public async Task A_nested_type_and_a_flat_type_with_the_same_joined_name_get_CAST012()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            public class Outer
            {
                [MapsTo(typeof(B))]
                public class Inner
                {
                    public int Id { get; set; }
                }
            }

            [MapsTo(typeof(B))]
            public class OuterInner
            {
                public int Id { get; set; }
            }

            public class B
            {
                public int Id { get; set; }
            }
            """);

        await Assert.That(run.GeneratorDiagnostics.Where(d => d.Id == "CS8785")).IsEmpty();
        var clash = run.GeneratorDiagnostics.Single(d => d.Id == "CAST012");
        await Assert.That(clash.GetMessage()).IsEqualTo(
            "Castaway would write a class named OuterInnerMapping for both Outer.Inner and OuterInner. Rename one of the types, or set Namespace on its [MapsTo].");
        await Assert.That(clash.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(13);
        await Assert.That(run.CompileDiagnostics.Where(d => d.Id == "CS0101")).IsEmpty();
    }

    [Test]
    public async Task A_partial_class_with_MapsTo_on_two_parts_gets_one_class()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [MapsTo(typeof(B))]
            public partial class A
            {
                public int Id { get; set; }
            }

            [MapsTo(typeof(C))]
            public partial class A
            {
            }

            public class B
            {
                public int Id { get; set; }
            }

            public class C
            {
                public int Id { get; set; }
            }

            public static class Use
            {
                public static int Run(A a) => a.ToB().Id + a.ToC().Id;
            }
            """);

        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.Result.Results[0].GeneratedSources.Count(s => s.HintName != "Castaway.Attributes.g.cs")).IsEqualTo(1);
    }
}
