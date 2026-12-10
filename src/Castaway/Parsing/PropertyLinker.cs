using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Pairs the properties of two types: first by <c>[MapFrom]</c> on either side, then by name, then by flattening
/// (<c>CustomerName</c> reads <c>Customer.Name</c>, and the way back rebuilds <c>Customer</c>). A property is linked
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
    private readonly List<FlatLink> flats = new();

    private PropertyLinker(INamedTypeSymbol source, INamedTypeSymbol target, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        this.source = source;
        this.target = target;
        this.location = location;
        this.diagnostics = diagnostics;
        sourceProperties = TypeFacts.Properties(source);
        targetProperties = TypeFacts.Properties(target);
    }

    /// <summary>The links between the two types. <paramref name="flats"/> gets the flattened ones.</summary>
    public static List<PropertyLink> Link(
        INamedTypeSymbol source,
        INamedTypeSymbol target,
        Compilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        out List<FlatLink> flats)
    {
        var linker = new PropertyLinker(source, target, location, diagnostics);
        linker.LinkByMapFrom(linker.targetProperties, target, linker.sourceProperties, source, targetIsOwner: true);
        linker.LinkByMapFrom(linker.sourceProperties, source, linker.targetProperties, target, targetIsOwner: false);
        linker.LinkByName();
        linker.Flatten(linker.targetProperties, source, compilation, forward: true);
        linker.Flatten(linker.sourceProperties, target, compilation, forward: false);
        linker.MarkRoots();
        flats = linker.flats;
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

    /// <summary>Links each property still without a partner to a path on the other type, if its name spells one.</summary>
    private void Flatten(List<IPropertySymbol> owners, INamedTypeSymbol otherType, Compilation compilation, bool forward)
    {
        foreach (var owner in owners)
        {
            if (!linked.Contains(owner) && !IsIgnored(owner) && MapFromName(owner) is null
                && FlatPath.Find(otherType, owner.Name, compilation) is { } path)
            {
                linked.Add(owner);
                flats.Add(new FlatLink(forward, path, owner));
            }
        }
    }

    /// <summary>
    /// A root that only flattening reads, such as <c>Customer</c> for <c>CustomerName</c>, has no partner to fill it
    /// on the way back, so those links rebuild it there (<see cref="Unflattener"/>). A root linked to a property of
    /// its own, or with <c>[MapIgnore]</c>, is left alone.
    /// </summary>
    private void MarkRoots()
    {
        var roots = new List<IPropertySymbol>();
        for (var i = 0; i < flats.Count; i++)
        {
            var root = flats[i].Root;
            if (!linked.Contains(root))
            {
                flats[i] = flats[i] with { Unflattens = true };
                roots.Add(root);
            }
        }

        foreach (var root in roots)
        {
            linked.Add(root);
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
