namespace Castaway.Tests;

/// <summary>
/// A <c>Nullable&lt;T&gt;</c> going to a plain value type is CAST004, as a nullable reference type going to one that
/// isn't nullable is.
/// </summary>
public class NullableValueTests
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using Castaway;

        """;

    private const string Message = "A.Count can be null, but B.Count can't. Make B.Count nullable, or convert it with [MapWith].";

    [Test]
    [Arguments(
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public int? Count { get; set; }
        }

        public class B
        {
            public int Count { get; set; }
        }
        """,
        12,
        Message)]
    [Arguments(
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public int? Count { get; set; }
        }

        public class B
        {
            public long Count { get; set; }
        }
        """,
        12,
        Message)]
    [Arguments(
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public int? Count { get; set; }
        }

        public record B(int Count);
        """,
        10,
        Message)]
    [Arguments(
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public List<int?> Count { get; set; } = new();
        }

        public class B
        {
            public int[] Count { get; set; } = [];
        }
        """,
        12,
        "An item of A.Count can be null, but an item of B.Count can't. Make an item of B.Count nullable, or convert it with [MapWith].")]
    [Arguments(
        """
        [MapsTo(typeof(B), Direction = MapDirection.To)]
        public class A
        {
            public Inner Inner { get; set; } = new();
        }

        public class Inner
        {
            public int? Count { get; set; }
        }

        public class B
        {
            public int InnerCount { get; set; }
        }
        """,
        17,
        "A.Inner.Count can be null, but B.InnerCount can't. Make B.InnerCount nullable, or convert it with [MapWith].")]
    public async Task Reports_cast004(string body, int line, string message)
    {
        var run = GeneratorHarness.Run(Header + body);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST004"]);
        var diagnostic = run.GeneratorDiagnostics[0];
        await Assert.That(diagnostic.GetMessage()).IsEqualTo(message);
        await Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1).IsEqualTo(line);
    }

    [Test]
    public async Task Leaves_types_that_wouldnt_convert_anyway_to_cast005()
    {
        var run = GeneratorHarness.Run(Header + """
            public struct Money
            {
                public int Cents { get; set; }
            }

            [MapsTo(typeof(B), Direction = MapDirection.To)]
            public class A
            {
                public int? Count { get; set; }
                public Money? Price { get; set; }
            }

            public class B
            {
                public Guid Count { get; set; }
                public decimal Price { get; set; }
            }
            """);
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(["CAST005", "CAST005"]);
    }

    [Test]
    public async Task Maps_the_plain_value_back_to_the_nullable_one_and_takes_a_converter_the_other_way()
    {
        var result = GeneratorHarness.RunCheck(Header + """
            [MapsTo(typeof(B))]
            public class A
            {
                [MapWith(typeof(Conv), nameof(Conv.OrZero), nameof(Conv.Keep))]
                public int? Count { get; set; }
            }

            public class B
            {
                public int Count { get; set; }
            }

            public static class Conv
            {
                public static int OrZero(int? value) => value ?? 0;

                public static int? Keep(int value) => value;
            }

            public static class Check
            {
                public static string Run()
                {
                    var empty = new A().ToB();
                    var back = new B { Count = 3 }.ToA();
                    return empty.Count == 0 && back.Count == 3 ? "ok" : $"{empty.Count} {back.Count}";
                }
            }
            """);
        await Assert.That(result).IsEqualTo("ok");
    }
}
