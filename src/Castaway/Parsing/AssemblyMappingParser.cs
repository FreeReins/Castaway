using System.Collections.Generic;
using System.Threading;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>
/// Reads the <c>[assembly: MapsTo(typeof(Source), typeof(Target))]</c> attributes in one file. Each source type
/// gets one model per namespace, from the file with its first attribute, holding every attribute in the assembly that maps from
/// it. A source that has <c>[MapsTo]</c> on its class is left to that class's model.
/// </summary>
internal static class AssemblyMappingParser
{
    public static ParseResult Parse(GeneratorAttributeSyntaxContext context, CancellationToken token)
    {
        var compilation = (CSharpCompilation)context.SemanticModel.Compilation;
        var all = MapsToReader.On(compilation.Assembly);
        var models = new List<MappingModel>();
        var problems = new List<DiagnosticInfo>();
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var attribute in context.Attributes)
        {
            token.ThrowIfCancellationRequested();
            if (!MapsToReader.NamesSource(attribute))
            {
                problems.Add(DiagnosticInfo.Create(Diagnostics.AssemblyNeedsTwoTypes, MapsToReader.LocationOf(attribute)));
                continue;
            }

            if (MapsToReader.Source(attribute) is not { } source || !seen.Add(source))
            {
                continue;
            }

            var attributes = MapsToReader.ForSource(all, source);
            var first = attributes[0].ApplicationSyntaxReference;
            if (first?.SyntaxTree == context.TargetNode.SyntaxTree && !MappingParser.HasClassAttribute(source, compilation))
            {
                var diagnostics = new List<DiagnosticInfo>();
                models.AddRange(MappingParser.Build(source, attributes, MapsToReader.LocationOf(attributes[0]), compilation, diagnostics, token));
            }
        }

        return new ParseResult(new EquatableArray<MappingModel>([.. models]), new EquatableArray<DiagnosticInfo>([.. problems]));
    }
}
