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
/// declared, or one per namespace when they name several.
/// </summary>
internal static class MappingParser
{
    /// <summary>
    /// The type's models, or none when this is a later part of a partial type: the part with the first
    /// <c>[MapsTo]</c> reads every part's attributes, so the type isn't read twice.
    /// </summary>
    public static List<MappingModel> Parse(GeneratorAttributeSyntaxContext context, CancellationToken token)
    {
        var source = (INamedTypeSymbol)context.TargetSymbol;
        var onClass = MapsToReader.On(source);
        if (!IsFirstPart(context.TargetNode, onClass))
        {
            return new List<MappingModel>();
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

    /// <summary>
    /// The models for <paramref name="source"/>, with one pair per attribute in <paramref name="attributes"/>. There's
    /// one model, unless attributes name different namespaces for the class: then there's one for each.
    /// </summary>
    public static List<MappingModel> Build(
        INamedTypeSymbol source,
        List<AttributeData> attributes,
        LocationInfo? location,
        CSharpCompilation compilation,
        List<DiagnosticInfo> diagnostics,
        CancellationToken token)
    {
        var sourceIsPublic = true;
        var drafts = new List<MappingDraft>();
        if (Check(source, location, diagnostics, ref sourceIsPublic))
        {
            foreach (var attribute in attributes)
            {
                token.ThrowIfCancellationRequested();
                if (MapsToReader.Target(attribute) is not { } target)
                {
                    continue;
                }

                var targetLocation = MapsToReader.LocationOf(attribute) ?? location;
                var ns = Namespace(source, attribute, targetLocation, diagnostics);
                var draft = drafts.Find(d => d.Namespace == ns);
                if (draft is null)
                {
                    draft = new MappingDraft(source, ns) { IsPublic = sourceIsPublic };
                    drafts.Add(draft);
                }

                var targetIsPublic = true;
                if (Check(target, targetLocation, draft.Diagnostics, ref targetIsPublic))
                {
                    CheckAccess(source, target, attribute, targetLocation, draft.Diagnostics);
                    draft.IsPublic &= targetIsPublic;
                    draft.Pairs.Add(PairBuilder.Build(source, target, attribute, compilation, draft.Diagnostics));
                }
            }
        }

        if (drafts.Count == 0)
        {
            drafts.Add(new MappingDraft(source, MappingDraft.NamespaceOf(source)));
        }

        // Problems with the type itself go with its first model, so they're reported once.
        drafts[0].Diagnostics.InsertRange(0, diagnostics);
        return drafts.ConvertAll(d => d.ToModel(location));
    }

    /// <summary>The namespace for the class: the one the attribute names, or else the source type's.</summary>
    private static string? Namespace(INamedTypeSymbol source, AttributeData attribute, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        if (AttributeReader.Named(attribute, "Namespace") is not string name)
        {
            return MappingDraft.NamespaceOf(source);
        }

        foreach (var part in name.Split('.'))
        {
            if (!SyntaxFacts.IsValidIdentifier(part) || SyntaxFacts.GetKeywordKind(part) != SyntaxKind.None)
            {
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.InvalidNamespace, location, name));
                return MappingDraft.NamespaceOf(source);
            }
        }

        return name;
    }

    /// <summary>Reports a mapping set to public between types that aren't: its methods wouldn't compile.</summary>
    private static void CheckAccess(
        INamedTypeSymbol source, INamedTypeSymbol target, AttributeData attribute, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        if (MapsToReader.Access(attribute) == MethodAccess.Public)
        {
            var hidden = !TypeFacts.IsPublic(source) ? source : !TypeFacts.IsPublic(target) ? target : null;
            if (hidden is not null)
            {
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.CannotBePublic, location, source.Name, target.Name, hidden.Name));
            }
        }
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
