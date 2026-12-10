using System.Collections.Generic;
using System.Threading;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Castaway.Parsing;

/// <summary>
/// Reads a class with <c>[MapsTo]</c> into a <see cref="MappingModel"/>. The class's model also takes every
/// <c>[assembly: MapsTo]</c> that maps from it, so a type gets one model and one file however its mappings are
/// declared.
/// </summary>
internal static class MappingParser
{
    /// <summary>
    /// The model for the type, or null when this is a later part of a partial type: the part with the first
    /// <c>[MapsTo]</c> reads every part's attributes, so the type gets one model and one file.
    /// </summary>
    public static MappingModel? Parse(GeneratorAttributeSyntaxContext context, CancellationToken token)
    {
        var source = (INamedTypeSymbol)context.TargetSymbol;
        var onClass = MapsToReader.On(source);
        if (!IsFirstPart(context.TargetNode, onClass))
        {
            return null;
        }

        var compilation = (CSharpCompilation)context.SemanticModel.Compilation;
        var location = LocationInfo.From(((TypeDeclarationSyntax)context.TargetNode).Identifier.GetLocation());
        var diagnostics = new List<DiagnosticInfo>();
        var attributes = new List<AttributeData>();
        foreach (var attribute in onClass)
        {
            if (MapsToReader.NamesSource(attribute))
            {
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.ClassTakesOneType, MapsToReader.LocationOf(attribute) ?? location, source.Name));
            }
            else
            {
                attributes.Add(attribute);
            }
        }

        attributes.AddRange(MapsToReader.ForSource(MapsToReader.On(compilation.Assembly), source));
        return Build(source, attributes, location, compilation, diagnostics, token);
    }

    /// <summary>True when <paramref name="type"/> is declared in this compilation with <c>[MapsTo]</c> on it.</summary>
    public static bool HasClassAttribute(INamedTypeSymbol type, Compilation compilation) =>
        SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) && MapsToReader.On(type).Count > 0;

    /// <summary>The model for <paramref name="source"/> with one pair per attribute in <paramref name="attributes"/>.</summary>
    public static MappingModel Build(
        INamedTypeSymbol source,
        List<AttributeData> attributes,
        LocationInfo? location,
        CSharpCompilation compilation,
        List<DiagnosticInfo> diagnostics,
        CancellationToken token)
    {
        var pairs = new List<PairModel>();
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
                if (MapsToReader.Target(attribute) is { } target)
                {
                    var targetLocation = MapsToReader.LocationOf(attribute) ?? location;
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
