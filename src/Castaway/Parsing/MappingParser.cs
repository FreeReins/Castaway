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
    /// <summary>
    /// The model for the type, or null when this is a later part of a partial type: the part with the first
    /// <c>[MapsTo]</c> reads every part's attributes, so the type gets one model and one file.
    /// </summary>
    public static MappingModel? Parse(GeneratorAttributeSyntaxContext context, CancellationToken token)
    {
        var source = (INamedTypeSymbol)context.TargetSymbol;
        var attributes = MapsToAttributes(source);
        if (!IsFirstPart(context.TargetNode, attributes))
        {
            return null;
        }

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

        // Dots between containing types keep Outer.Inner and OuterInner apart, so two files never share a name.
        var hintName = (ns is null ? string.Empty : ns + ".") + string.Join(".", chain) + "Mapping.g.cs";
        var isPublic = true;

        if (Check(source, location, diagnostics, ref isPublic))
        {
            foreach (var attribute in attributes)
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
            string.Join(".", chain),
            new EquatableArray<PairModel>([.. pairs]),
            new EquatableArray<DiagnosticInfo>([.. diagnostics]),
            location);
    }

    private static List<AttributeData> MapsToAttributes(INamedTypeSymbol source)
    {
        var result = new List<AttributeData>();
        foreach (var attribute in source.GetAttributes())
        {
            if (TypeFacts.IsNamed(attribute.AttributeClass, KnownNames.MapsTo))
            {
                result.Add(attribute);
            }
        }

        return result;
    }

    private static bool IsFirstPart(SyntaxNode node, List<AttributeData> attributes)
    {
        var first = attributes.Count == 0 ? null : attributes[0].ApplicationSyntaxReference;
        return first is null || (first.SyntaxTree == node.SyntaxTree && node.Span.Contains(first.Span));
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
