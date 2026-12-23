using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary>Runs the generator over a source string and compiles or loads the result.</summary>
internal static class GeneratorHarness
{
    private static readonly MetadataReference[] NetReferences =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();

    private static readonly MetadataReference[] NetStandardReferences =
        [MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "refs", "netstandard.dll"))];

    /// <summary>
    /// The warnings the .NET SDK turns off in every project: a library built for an older framework referencing
    /// older versions of framework assemblies, as Entity Framework's SQLite provider does.
    /// </summary>
    private static readonly Dictionary<string, ReportDiagnostic> SdkSuppressions = new()
    {
        ["CS1701"] = ReportDiagnostic.Suppress,
        ["CS1702"] = ReportDiagnostic.Suppress,
    };

    public static GeneratorRun Run(string source, LanguageVersion language = LanguageVersion.Latest, bool netStandard = false)
    {
        var compilation = Compilation(source, language, netStandard);
        var driver = Driver(language).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var generatorDiagnostics);
        var result = driver.GetRunResult();
        var compileDiagnostics = output.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning).ToImmutableArray();
        return new GeneratorRun(result, output, generatorDiagnostics, compileDiagnostics);
    }

    public static CSharpCompilation Compilation(string source, LanguageVersion language = LanguageVersion.Latest, bool netStandard = false)
    {
        var options = new CSharpParseOptions(language);
        var nullable = language >= LanguageVersion.CSharp8 ? NullableContextOptions.Enable : NullableContextOptions.Disable;
        return CSharpCompilation.Create(
            "TestAssembly" + Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(source, options, path: "Input.cs")],
            netStandard ? NetStandardReferences : NetReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: nullable)
                .WithSpecificDiagnosticOptions(SdkSuppressions));
    }

    public static GeneratorDriver Driver(LanguageVersion language = LanguageVersion.Latest) =>
        CSharpGeneratorDriver.Create(
            [new MapperGenerator().AsSourceGenerator()],
            parseOptions: new CSharpParseOptions(language),
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    /// <summary>Compiles the generator's output and calls <c>Check.Run()</c>, which returns "ok" or what went wrong.</summary>
    public static string RunCheck(string source)
    {
        var run = Run(source);
        if (run.CompileDiagnostics.Length > 0 || run.GeneratorDiagnostics.Length > 0)
        {
            return string.Join("\n", run.GeneratorDiagnostics.Concat(run.CompileDiagnostics));
        }

        using var stream = new MemoryStream();
        var emitted = run.Output.Emit(stream);
        if (!emitted.Success)
        {
            return string.Join("\n", emitted.Diagnostics);
        }

        stream.Position = 0;
        var context = new AssemblyLoadContext("check", isCollectible: true);
        try
        {
            var assembly = context.LoadFromStream(stream);
            var method = assembly.GetType("Check")!.GetMethod("Run", BindingFlags.Public | BindingFlags.Static)!;
            return (string)method.Invoke(null, null)!;
        }
        finally
        {
            context.Unload();
        }
    }
}
