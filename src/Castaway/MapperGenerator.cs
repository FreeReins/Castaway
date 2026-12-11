using Castaway.Emit;
using Castaway.Model;
using Castaway.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Castaway;

/// <summary>
/// Writes mapping methods for every class with <c>[MapsTo]</c>, and every type named first in
/// <c>[assembly: MapsTo]</c>. Each type is read into a cacheable model. The
/// code for one class depends only on its own model and on the methods of other classes that it calls, so an edit
/// rewrites only the files it affects. Diagnostics come from a separate output that keeps source locations, so
/// moving lines updates them without rewriting any file.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class MapperGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output => output.AddSource(AttributeSource.HintName, AttributeSource.Text));

        var found = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                KnownNames.MapsTo,
                static (node, _) => node is TypeDeclarationSyntax or CompilationUnitSyntax,
                static (syntax, token) => syntax.TargetNode is CompilationUnitSyntax
                    ? AssemblyMappingParser.Parse(syntax, token)
                    : ParseResult.Of(MappingParser.Parse(syntax, token)));

        var mappings = found
            .SelectMany(static (result, _) => result.Models)
            .WithTrackingName(TrackingNames.Mappings);

        var emitModels = mappings
            .Select(static (model, _) => model.ForEmit())
            .WithTrackingName(TrackingNames.EmitModels);

        var options = Options(context);

        var methodTable = emitModels
            .Combine(options)
            .Select(static (input, _) => MethodTable.Entries(input.Left, input.Right))
            .Collect()
            .Select(static (parts, _) => MethodTable.Join(parts))
            .WithTrackingName(TrackingNames.MethodTable);

        var classNames = emitModels
            .Select(static (model, _) => model.GeneratedName)
            .Collect()
            .Select(static (names, _) => new EquatableArray<GeneratedName>([.. names]))
            .WithTrackingName(TrackingNames.ClassNames);

        var inputs = emitModels
            .Combine(methodTable)
            .Combine(classNames)
            .Combine(options)
            .Select(static (input, _) => EmitInput.Create(input.Left.Left.Left, input.Left.Left.Right, input.Left.Right, input.Right))
            .WithTrackingName(TrackingNames.Inputs);

        var checks = mappings
            .Combine(methodTable)
            .Combine(classNames)
            .Combine(options)
            .Select(static (input, _) => EmitInput.Create(input.Left.Left.Left, input.Left.Left.Right, input.Left.Right, input.Right))
            .WithTrackingName(TrackingNames.Checks);

        context.RegisterSourceOutput(inputs, static (output, input) => Write(output, input));
        context.RegisterSourceOutput(checks, static (output, input) => MappingChecks.Run(input).ForEach(output.ReportDiagnostic));
        var converters = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                KnownNames.MapWith,
                static (node, _) => node is CompilationUnitSyntax,
                static (syntax, _) => ConverterAttribute.CheckAssembly(syntax));

        context.RegisterSourceOutput(found, static (output, result) => Report(output, result));
        context.RegisterSourceOutput(converters, static (output, result) => Report(output, result));
    }

    private static void Report(SourceProductionContext output, ParseResult result)
    {
        foreach (var diagnostic in result.Diagnostics)
        {
            output.ReportDiagnostic(diagnostic.ToDiagnostic());
        }
    }

    private static void Write(SourceProductionContext output, EmitInput input)
    {
        if (input.Model.Pairs.Count > 0 && input.ClashesWith is null)
        {
            output.AddSource(input.Model.HintName, MappingEmitter.Emit(input));
        }
    }

    /// <summary>
    /// Settings from three cheap sources: <c>[assembly: MapperDefaults]</c> (found like any other attribute, so other
    /// edits don't read it again), the language version, and which framework types exist.
    /// </summary>
    private static IncrementalValueProvider<GeneratorOptions> Options(IncrementalGeneratorInitializationContext context)
    {
        var defaults = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                KnownNames.MapperDefaults,
                static (node, _) => node is CompilationUnitSyntax,
                static (syntax, _) => (
                    To: AttributeReader.Named(syntax.Attributes[0], "ToMethod") as string,
                    From: AttributeReader.Named(syntax.Attributes[0], "FromMethod") as string,
                    Access: MapsToReader.Access(syntax.Attributes[0])))
            .Collect()
            .Select(static (found, _) => found.IsEmpty ? default : found[0]);

        var nullable = context.ParseOptionsProvider
            .Select(static (parse, _) => ((CSharpParseOptions)parse).LanguageVersion >= LanguageVersion.CSharp8);

        var framework = context.CompilationProvider
            .Select(static (compilation, _) => FrameworkFeatures.Read(compilation));

        return defaults
            .Combine(nullable)
            .Combine(framework)
            .Select(static (input, _) => new GeneratorOptions(
                ToMethod: input.Left.Left.To,
                FromMethod: input.Left.Left.From,
                Access: input.Left.Left.Access,
                UseCollectionsMarshal: input.Right.CollectionsMarshal,
                UseNullableSyntax: input.Left.Right,
                UseSetCapacity: input.Right.SetCapacity,
                UseNonEnumeratedCount: input.Right.NonEnumeratedCount))
            .WithTrackingName(TrackingNames.Options);
    }
}
