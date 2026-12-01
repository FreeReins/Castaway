using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Pairs the properties of two types: first by <c>[MapFrom]</c> on either side, then by name. A property is linked
/// at most once. Links with <c>[MapIgnore]</c> on either side are dropped, and a settable property left without a
/// partner is CAST001.
/// </summary>
internal sealed class PropertyLinker
{
    private readonly INamedTypeSymbol source;
    private readonly INamedTypeSymbol target;
    private readonly LocationInfo? location;
    private readonly List<DiagnosticInfo> diagnostics;
    private readonly List<IPropertySymbol> sourceProperties;
    private readonly List<IPropertySymbol> targetProperties;
    private readonly HashSet<IPropertySymbol> linked = new(SymbolEqualityComparer.Default);
    private readonly List<PropertyLink> links = new();

    private PropertyLinker(INamedTypeSymbol source, INamedTypeSymbol target, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        this.source = source;
        this.target = target;
        this.location = location;
        this.diagnostics = diagnostics;
        sourceProperties = TypeFacts.Properties(source);
        targetProperties = TypeFacts.Properties(target);
    }

    public static List<PropertyLink> Link(
        INamedTypeSymbol source,
        INamedTypeSymbol target,
        Compilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var linker = new PropertyLinker(source, target, location, diagnostics);
        linker.LinkByMapFrom(linker.targetProperties, target, linker.sourceProperties, source, targetIsOwner: true);
        linker.LinkByMapFrom(linker.sourceProperties, source, linker.targetProperties, target, targetIsOwner: false);
        linker.LinkByName();
        linker.ReportUnmatched(linker.sourceProperties, source, target, compilation);
        linker.ReportUnmatched(linker.targetProperties, target, source, compilation);
        linker.links.RemoveAll(link => IsIgnored(link.Source) || IsIgnored(link.Target));
        return linker.links;
    }

    private static string? MapFromName(IPropertySymbol property) =>
        AttributeReader.Argument(AttributeReader.Find(property, KnownNames.MapFrom), 0) as string;

    private static bool IsIgnored(IPropertySymbol property) => AttributeReader.Has(property, KnownNames.MapIgnore);

    /// <summary>Links each property with <c>[MapFrom("Name")]</c> to <c>Name</c> on the other type.</summary>
    private void LinkByMapFrom(
        List<IPropertySymbol> owners,
        INamedTypeSymbol ownerType,
        List<IPropertySymbol> others,
        INamedTypeSymbol otherType,
        bool targetIsOwner)
    {
        foreach (var owner in owners)
        {
            if (MapFromName(owner) is not { } name)
            {
                continue;
            }

            var other = others.FirstOrDefault(p => p.Name == name);
            if (other is null)
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.MapFromMissing, MemberClassifier.LocationOf(owner, location), ownerType.Name, owner.Name, name, otherType.Name));
            }
            else if (targetIsOwner)
            {
                Pair(other, owner);
            }
            else
            {
                Pair(owner, other);
            }
        }
    }

    /// <summary>Links the remaining properties that have the same name and no <c>[MapFrom]</c>.</summary>
    private void LinkByName()
    {
        foreach (var targetProperty in targetProperties)
        {
            var sourceProperty = sourceProperties.FirstOrDefault(p => p.Name == targetProperty.Name);
            if (sourceProperty is not null && MapFromName(sourceProperty) is null && MapFromName(targetProperty) is null)
            {
                Pair(sourceProperty, targetProperty);
            }
        }
    }

    private void Pair(IPropertySymbol sourceProperty, IPropertySymbol targetProperty)
    {
        if (!linked.Contains(sourceProperty) && !linked.Contains(targetProperty))
        {
            linked.Add(sourceProperty);
            linked.Add(targetProperty);
            links.Add(new PropertyLink(sourceProperty, targetProperty));
        }
    }

    private void ReportUnmatched(List<IPropertySymbol> properties, INamedTypeSymbol owner, INamedTypeSymbol other, Compilation compilation)
    {
        foreach (var property in properties)
        {
            if (!linked.Contains(property) && !IsIgnored(property) && TypeFacts.CanWrite(property, compilation))
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.UnmatchedProperty, MemberClassifier.LocationOf(property, location), owner.Name, property.Name, other.Name));
            }
        }
    }
}
