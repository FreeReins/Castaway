namespace Castaway.Tests;

/// <summary>The diagnostics enum conversions report: its id, the line it points at, and its message.</summary>
public class EnumDiagnosticTests
{
    private const string Header = """
        using System.Collections.Generic;
        using Castaway;

        """;

    [Test]
    [Arguments(
        "CAST016",
        """
        public enum Status { Draft, Archived }
        public enum StatusDto { Draft }

        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public Status Status { get; set; }
        }

        public class B
        {
            public StatusDto Status { get; set; }
        }
        """,
        14,
        "StatusDto has no member named Archived, so A.Status can't be mapped to B.Status by name. Add Archived to StatusDto, or convert the property with [MapWith].")]
    [Arguments(
        "CAST004",
        """
        public enum Status { Draft }
        public enum StatusDto { Draft }

        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public Status? Status { get; set; }
        }

        public class B
        {
            public StatusDto Status { get; set; }
        }
        """,
        14,
        "A.Status can be null, but B.Status can't. Make B.Status nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST004",
        """
        public enum Status { Draft }

        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public string? Status { get; set; }
        }

        public class B
        {
            public Status Status { get; set; }
        }
        """,
        13,
        "A.Status can be null, but B.Status can't. Make B.Status nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST004",
        """
        public enum Status { Draft }

        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public List<string?> Statuses { get; set; } = new();
        }

        public class B
        {
            public List<Status> Statuses { get; set; } = new();
        }
        """,
        13,
        "An item of A.Statuses can be null, but an item of B.Statuses can't. Make an item of B.Statuses nullable, or convert it with [MapWith].")]
    [Arguments(
        "CAST005",
        """
        public enum Status { Draft }
        public enum StatusDto { Draft }

        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public List<Status?> Statuses { get; set; } = new();
        }

        public class B
        {
            public List<StatusDto?> Statuses { get; set; } = new();
        }
        """,
        14,
        "A.Statuses is List<Status?> and B.Statuses is List<StatusDto?>, and there's no mapping between them. Add [MapsTo] to one of the types, or convert it with [MapWith].")]
    public async Task Reports(string id, string body, int line, string message)
    {
        var run = GeneratorHarness.Run(Header + body);
        var diagnostic = run.GeneratorDiagnostics.FirstOrDefault(d => d.Id == id);
        await Assert.That(diagnostic).IsNotNull();
        await Assert.That(diagnostic!.GetMessage()).IsEqualTo(message);
        await Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(line);
    }

    [Test]
    public async Task Reports_each_value_with_no_name_on_the_other_enum_and_writes_no_conversion()
    {
        var run = GeneratorHarness.Run(Header + """
            public enum Status { Draft, Archived, Deleted, Gone = Deleted }
            public enum StatusDto { Draft, Gone }

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public Status Status { get; set; }
            }

            public class B
            {
                public StatusDto Status { get; set; }
            }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.GetMessage())).IsEquivalentTo([
            "StatusDto has no member named Archived, so A.Status can't be mapped to B.Status by name. Add Archived to StatusDto, or convert the property with [MapWith].",
        ]);
        await Assert.That(run.MappingText).DoesNotContain("Status =");
    }
}
