namespace Castaway.Tests;

/// <summary>The diagnostics built-in conversions report: its id, the line it points at, and its message.</summary>
public class ConversionDiagnosticTests
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using Castaway;

        """;

    [Test]
    [Arguments(
        "CAST004",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public int? Count { get; set; }
        }

        public class B
        {
            public string Count { get; set; } = "";
        }
        """,
        12,
        "A.Count can be null, but B.Count can't. Make B.Count nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST004",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public string? Count { get; set; }
        }

        public class B
        {
            public int Count { get; set; }
        }
        """,
        12,
        "A.Count can be null, but B.Count can't. Make B.Count nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST004",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public DateTime? Day { get; set; }
        }

        public class B
        {
            public DateOnly Day { get; set; }
        }
        """,
        12,
        "A.Day can be null, but B.Day can't. Make B.Day nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST004",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public List<string?> Sizes { get; set; } = new();
        }

        public class B
        {
            public List<int> Sizes { get; set; } = new();
        }
        """,
        12,
        "An item of A.Sizes can be null, but an item of B.Sizes can't. Make an item of B.Sizes nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST005",
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public List<int?> Sizes { get; set; } = new();
        }

        public class B
        {
            public List<string?> Sizes { get; set; } = new();
        }
        """,
        12,
        "A.Sizes is List<int?> and B.Sizes is List<string?>, and there's no mapping between them. Add [MapsTo] to one of the types, or convert it with [MapWith].")]
    public async Task Reports(string id, string body, int line, string message)
    {
        var run = GeneratorHarness.Run(Header + body);
        var diagnostic = run.GeneratorDiagnostics.FirstOrDefault(d => d.Id == id);
        await Assert.That(diagnostic).IsNotNull();
        await Assert.That(diagnostic!.GetMessage()).IsEqualTo(message);
        await Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(line);
    }

    [Test]
    public async Task Leaves_types_it_has_no_conversion_for_to_cast005()
    {
        var run = GeneratorHarness.Run(Header + """
            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public DateTime When { get; set; }
                public Uri Link { get; set; } = new Uri("https://example.com");
            }

            public class B
            {
                public TimeOnly When { get; set; }
                public string Link { get; set; } = "";
            }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST005", "CAST005"]);
    }
}
