using System.Collections.Generic;
using System.Threading;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Castaway.Parsing;

/// <summary>Reads a class with <c>[MapsTo]</c> into a <see cref="MappingModel"/>.</summary>
internal static class MappingParser
{
    public static MappingModel Parse(GeneratorAttributeSyntaxContext context, CancellationToken token)
    {
        var source = (INamedTypeSymbol)context.TargetSymbol;
        var compilation = (CSharpCompilation)context.SemanticModel.Compilation;
        var diagnostics = new List<DiagnosticInfo>();
        var pairs = new List<PairModel>();
        var location = LocationInfo.From(((TypeDeclarationSyntax)context.TargetNode).Identifier.GetLocation());

        var chain = new List<string>();
        for (var current = source; current is not null; current = current.ContainingType)
        {
            chain.Insert(0, current.Name);
        }

        var ns = source.ContainingNamespace.IsGlobalNamespace ? null : source.ContainingNamespace.ToDisplayString();
        var className = string.Concat(chain) + "Mapping";
        var hintName = (ns is null ? string.Empty : ns + ".") + className + ".g.cs";
        var isPublic = true;

        if (Check(source, location, diagnostics, ref isPublic))
        {
            foreach (var attribute in context.Attributes)
            {
                token.ThrowIfCancellationRequested();
                if (AttributeReader.Argument(attribute, 0) is INamedTypeSymbol { TypeKind: not TypeKind.Error } target)
                {
                    var targetLocation = LocationInfo.From(attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation()) ?? location;
                    if (Check(target, targetLocation, diagnostics, ref isPublic))
                    {
                        pairs.Add(PairBuilder.Build(source, target, attribute, compilation, diagnostics));
                    }
                }
            }
        }

        return new MappingModel(
            ns,
            className,
            hintName,
            isPublic,
            source.Name,
            new EquatableArray<PairModel>([.. pairs]),
            new EquatableArray<DiagnosticInfo>([.. diagnostics]));
    }

    private static bool Check(INamedTypeSymbol type, LocationInfo? location, List<DiagnosticInfo> diagnostics, ref bool isPublic)
    {
        if (TypeFacts.IsGeneric(type))
        {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.GenericNotSupported, location, type.Name));
            return false;
        }

        if (!TypeFacts.IsAccessible(type, out var typeIsPublic))
        {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.TypeNotAccessible, location, type.Name));
            return false;
        }

        isPublic &= typeIsPublic;
        return true;
    }
}
