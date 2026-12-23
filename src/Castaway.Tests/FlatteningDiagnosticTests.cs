namespace Castaway.Tests;

/// <summary>The diagnostics flattening reports: its id, the line it points at, and its message.</summary>
public class FlatteningDiagnosticTests
{
    private const string Header = """
        using System.Collections.Generic;
        using Castaway;

        """;

    [Test]
    [Arguments(
        "CAST001",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            [MapIgnore]
            public Inner Inner { get; set; } = new();
        }

        public class B
        {
            public string InnerName { get; set; } = "";
        }

        public class Inner
        {
            public string Name { get; set; } = "";
        }
        """,
        12,
        "B.InnerName has no match on A. Add it there, mark it [MapIgnore], or name it in Ignore on [MapsTo].")]
    [Arguments(
        "CAST015",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public Inner Inner { get; set; } = new("");
        }

        public class B
        {
            public string InnerName { get; set; } = "";
        }

        public class Inner
        {
            public Inner(string name) => Name = name;

            public string Name { get; set; }
        }
        """,
        6,
        "A.Inner is flattened into B.InnerName, but mapping back from B can't rebuild A.Inner, because Inner has no constructor without parameters. Set Direction = MapDirection.To on [MapsTo], or add a property named Inner to B.")]
    [Arguments(
        "CAST015",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public string InnerName { get; set; } = "";
        }

        public class B
        {
            public Inner Inner { get; set; } = new();
        }

        public class Inner
        {
            public string Name { get; } = "";
        }
        """,
        11,
        "B.Inner is flattened into A.InnerName, but mapping back from A can't rebuild B.Inner, because Inner.Name can't be set. Set Direction = MapDirection.From on [MapsTo], or add a property named Inner to A.")]
    [Arguments(
        "CAST015",
        """
        [MapsTo(typeof(B))]
        public class A
        {
            public Inner Inner { get; set; } = new Concrete();
        }

        public class B
        {
            public string InnerName { get; set; } = "";
        }

        public abstract class Inner
        {
            public string Name { get; set; } = "";
        }

        public class Concrete : Inner
        {
        }
        """,
        6,
        "A.Inner is flattened into B.InnerName, but mapping back from B can't rebuild A.Inner, because Inner can't be created. Set Direction = MapDirection.To on [MapsTo], or add a property named Inner to B.")]
    [Arguments(
        "CAST004",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public Inner? Inner { get; set; }
        }

        public class B
        {
            public int InnerSize { get; set; }
        }

        public class Inner
        {
            public int Size { get; set; }
        }
        """,
        11,
        "A.Inner can be null, but B.InnerSize can't. Make B.InnerSize nullable, or convert it with [MapWith].")]
    public async Task Reports(string id, string body, int line, string message)
    {
        var run = GeneratorHarness.Run(Header + body);
        var diagnostic = run.GeneratorDiagnostics.FirstOrDefault(d => d.Id == id);
        await Assert.That(diagnostic).IsNotNull();
        await Assert.That(diagnostic!.GetMessage()).IsEqualTo(message);
        await Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(line);
    }
}
