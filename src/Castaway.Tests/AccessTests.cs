using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary><c>Accessibility</c> and <c>Namespace</c>: settings that can't work, and two projects mapping the same type.</summary>
public class AccessTests
{
    private const string Types = """
        public class A
        {
            public int Id { get; set; }
        }

        internal class B
        {
            public int Id { get; set; }
        }
        """;

    [Test]
    public async Task Reports_a_public_mapping_of_an_internal_type()
    {
        var run = GeneratorHarness.Run("""
            [assembly: Castaway.MapsTo(typeof(A), typeof(B), Accessibility = Castaway.MapperAccessibility.Public)]

            """ + Types);
        await Single(
            run,
            "CAST020",
            "The mapping between A and B can't be public, because B isn't. Make B public, or remove Accessibility = MapperAccessibility.Public from [MapsTo].");
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    [Arguments("")]
    [Arguments("App.")]
    [Arguments("App.Map-ping")]
    [Arguments("App.event")]
    public async Task Reports_a_namespace_that_is_not_one(string name)
    {
        var run = GeneratorHarness.Run($"[assembly: Castaway.MapsTo(typeof(A), typeof(B), Namespace = \"{name}\")]\n" + Types);
        await Single(run, "CAST019", $"Namespace = \"{name}\" on [MapsTo] isn't a namespace. Use names joined by dots, such as MyApp.Mapping.");
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    public async Task Reports_two_types_whose_classes_are_moved_to_the_same_name()
    {
        var run = GeneratorHarness.Run("""
            using Castaway;

            [assembly: MapsTo(typeof(V1.Order), typeof(Reply), Direction = MapDirection.To, Namespace = "App")]
            [assembly: MapsTo(typeof(V2.Order), typeof(Reply), Direction = MapDirection.To, Namespace = "App")]

            public class Reply { public int Id { get; set; } }

            namespace V1 { public class Order { public int Id { get; set; } } }

            namespace V2 { public class Order { public int Id { get; set; } } }
            """);
        await Single(
            run,
            "CAST012",
            "Castaway would write a class named OrderMapping for both V1.Order and V2.Order. Rename one of the types, or set Namespace on its [MapsTo].");
        await Assert.That(run.CompileDiagnostics).IsEmpty();
    }

    [Test]
    public async Task Two_projects_can_map_the_same_type_and_be_referenced_together()
    {
        var contracts = GeneratorHarness.Compilation("""
            namespace Contracts
            {
                public class Amount { public int Quantity { get; set; } }

                public record AmountReply(int Quantity);
            }
            """);
        var planning = Subsystem("Planning", contracts);
        var operations = Subsystem("Operations", contracts);
        var core = GeneratorHarness.Compilation("""
            using Contracts;

            public static class Core
            {
                // Each project's internal mapping is its own business, so this name is free here.
                public static int AmountMapping(Amount amount) => amount.Quantity;
            }
            """).AddReferences(contracts.ToMetadataReference(), planning, operations);

        await Assert.That(core.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning)).IsEmpty();
        var visible = new[] { planning, operations }
            .Select(r => (IAssemblySymbol)core.GetAssemblyOrModuleSymbol(r)!)
            .SelectMany(a => new[] { "Contracts.AmountMapping", "Planning.AmountMapping", "Operations.AmountMapping" }.Select(a.GetTypeByMetadataName))
            .Where(t => t is not null)
            .Select(t => $"{t!.ToDisplayString()} {t.DeclaredAccessibility}");
        await Assert.That(visible).IsEquivalentTo(["Planning.AmountMapping Internal", "Operations.AmountMapping Internal"]);
    }

    private static MetadataReference Subsystem(string name, CSharpCompilation contracts)
    {
        var compilation = GeneratorHarness.Compilation($$"""
            using Castaway;
            using Contracts;

            [assembly: MapperDefaults(Accessibility = MapperAccessibility.Internal)]
            [assembly: MapsTo(typeof(Amount), typeof(AmountReply), Direction = MapDirection.To, ToMethod = "ToReply", Namespace = "{{name}}")]

            namespace {{name}}
            {
                internal static class Use
                {
                    public static AmountReply Reply(Amount amount) => amount.ToReply();
                }
            }
            """).AddReferences(contracts.ToMetadataReference());
        GeneratorHarness.Driver().RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        return output.ToMetadataReference();
    }

    private static async Task Single(GeneratorRun run, string id, string message)
    {
        await Assert.That(run.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo([id]);
        await Assert.That(run.GeneratorDiagnostics[0].GetMessage()).IsEqualTo(message);
    }
}
