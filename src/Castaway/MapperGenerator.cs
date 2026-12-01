using System.Collections.Generic;
using Castaway.Emit;
using Castaway.Model;
using Castaway.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Castaway;

/// <summary>
/// Writes mapping methods for every class with <c>[MapsTo]</c>. Each class is read into a cacheable model; the
/// models are then combined, so a property whose type has its own mapping can call it.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class MapperGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output => output.AddSource(AttributeSource.HintName, AttributeSource.Text));

        var mappings = context.SyntaxProvider
            .ForAttributeWithMetadataName(KnownNames.MapsTo, static (node, _) => node is TypeDeclarationSyntax, static (syntax, token) => MappingParser.Parse(syntax, token))
            .WithTrackingName(TrackingNames.Mappings);

        var allMappings = mappings
            .Collect()
            .Select(static (models, _) => new EquatableArray<MappingModel>([.. models]))
            .WithTrackingName(TrackingNames.AllMappings);

        var options = context.CompilationProvider
            .Combine(context.ParseOptionsProvider)
            .Select(static (pair, _) => ReadOptions(pair.Left, pair.Right))
            .WithTrackingName(TrackingNames.Options);

        var inputs = mappings
            .Combine(allMappings)
            .Combine(options)
            .WithTrackingName(TrackingNames.Inputs);

        context.RegisterSourceOutput(inputs, static (output, input) => Write(output, input.Left.Left, input.Left.Right, input.Right));
    }

    private static void Write(SourceProductionContext output, MappingModel model, EquatableArray<MappingModel> allMappings, GeneratorOptions options)
    {
        foreach (var diagnostic in model.Diagnostics)
        {
            output.ReportDiagnostic(diagnostic.ToDiagnostic());
        }

        if (model.Pairs.Count == 0)
        {
            return;
        }

        var diagnostics = new List<Diagnostic>();
        var text = MappingEmitter.Emit(model, new MethodTable(allMappings, options), options, diagnostics);
        diagnostics.ForEach(output.ReportDiagnostic);
        output.AddSource(model.HintName, text);
    }

    private static GeneratorOptions ReadOptions(Compilation compilation, ParseOptions parseOptions)
    {
        var defaults = AttributeReader.Find(compilation.Assembly, KnownNames.MapperDefaults);
        var marshal = compilation.GetTypeByMetadataName("System.Runtime.InteropServices.CollectionsMarshal");
        var useMarshal = marshal is not null
            && compilation.IsSymbolAccessibleWithin(marshal, compilation.Assembly)
            && !marshal.GetMembers("SetCount").IsEmpty;
        return new GeneratorOptions(
            ToMethod: AttributeReader.Named(defaults, "ToMethod") as string,
            FromMethod: AttributeReader.Named(defaults, "FromMethod") as string,
            UseCollectionsMarshal: useMarshal,
            UseNullableSyntax: ((CSharpParseOptions)parseOptions).LanguageVersion >= LanguageVersion.CSharp8);
    }
}
