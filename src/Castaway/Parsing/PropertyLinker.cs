using System;
using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Pairs the properties of two types: first by <c>[MapFrom]</c> on either side, then by name, then by flattening
/// (<c>CustomerName</c> reads <c>Customer.Name</c>, and the way back rebuilds <c>Customer</c>). One left over with
/// a <c>[MapWith]</c> is computed from the whole object. A property is linked
/// at most once. Links with a side the mapping leaves out (<see cref="PairRules"/>) are dropped, and a settable property left without a
/// partner is CAST001.
/// </summary>
internal sealed class PropertyLinker
{
    private readonly INamedTypeSymbol source;
    private readonly INamedTypeSymbol target;
    private readonly PairRules rules;
    private readonly Compilation compilation;
    private readonly LocationInfo? location;
    private readonly List<DiagnosticInfo> diagnostics;
    private readonly List<IPropertySymbol> sourceProperties;
    private readonly List<IPropertySymbol> targetProperties;
    private readonly HashSet<IPropertySymbol> linked = new(SymbolEqualityComparer.Default);
    private readonly List<PropertyLink> links = new();
    private readonly List<FlatLink> flats = new();
    private readonly List<(IPropertySymbol Property, bool Forward)> computed = new();

    private PropertyLinker(INamedTypeSymbol source, INamedTypeSymbol target, PairRules rules, Compilation compilation, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        this.source = source;
        this.target = target;
        this.rules = rules;
        this.compilation = compilation;
        this.location = location;
        this.diagnostics = diagnostics;
        sourceProperties = TypeFacts.Properties(source);
        targetProperties = TypeFacts.Properties(target);
    }

    /// <summary>
    /// The links between the two types. <paramref name="flats"/> gets the flattened ones, and
    /// <paramref name="computed"/> the properties with no partner that a <c>[MapWith]</c> method fills, and
    /// <paramref name="dropped"/> the links with a side the mapping leaves out.
    /// </summary>
    public static List<PropertyLink> Link(
        INamedTypeSymbol source,
        INamedTypeSymbol target,
        PairRules rules,
        Compilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        out List<FlatLink> flats,
        out List<(IPropertySymbol Property, bool Forward)> computed,
        out List<PropertyLink> dropped)
    {
        var linker = new PropertyLinker(source, target, rules, compilation, location, diagnostics);
        linker.LinkByMapFrom(linker.targetProperties, target, linker.sourceProperties, source, targetIsOwner: true);
        linker.LinkByMapFrom(linker.sourceProperties, source, linker.targetProperties, target, targetIsOwner: false);
        linker.LinkByName();
        linker.Flatten(linker.targetProperties, source, forward: true);
        linker.Flatten(linker.sourceProperties, target, forward: false);
        linker.MarkRoots();
        linker.Compute(linker.targetProperties, target, forward: true);
        linker.Compute(linker.sourceProperties, source, forward: false);
        flats = linker.flats;
        computed = linker.computed;
        linker.ReportUnmatched(linker.sourceProperties, source, target);
        linker.ReportUnmatched(linker.targetProperties, target, source);
        dropped = linker.links.FindAll(link => rules.IsUnlinked(link.Source) || rules.IsUnlinked(link.Target));
        linker.links.RemoveAll(dropped.Contains);
        return linker.links;
    }

    private static string? MapFromName(IPropertySymbol property) =>
        AttributeReader.Argument(AttributeReader.Find(property, KnownNames.MapFrom), 0) as string;

    /// <summary>
    /// Links each property with <c>[MapFrom("Name")]</c> to <c>Name</c> on the other type, or with
    /// <c>[MapFrom("Customer.Name")]</c> to that path on it, as flattening does.
    /// </summary>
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

            if (name.Contains("."))
            {
                LinkByPath(owner, ownerType, name, otherType, forward: targetIsOwner);
                continue;
            }

            var other = others.FirstOrDefault(p => p.Name == name);
            if (other is null)
            {
                ReportMissing(owner, ownerType, name, otherType.Name, name);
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

    private void LinkByPath(IPropertySymbol owner, INamedTypeSymbol ownerType, string name, INamedTypeSymbol otherType, bool forward)
    {
        if (FlatPath.Resolve(otherType, name, compilation, out var missing) is not { } path)
        {
            ReportMissing(owner, ownerType, name, TypeFacts.Display(missing.Type), missing.Name);
        }
        else if (!rules.IsUnlinked(owner) && linked.Add(owner))
        {
            flats.Add(new FlatLink(forward, path, owner, IsNamed: true));
        }
    }

    private void ReportMissing(IPropertySymbol owner, INamedTypeSymbol ownerType, string name, string type, string part) =>
        diagnostics.Add(DiagnosticInfo.Create(
            Diagnostics.MapFromMissing, MemberClassifier.LocationOf(owner, location), ownerType.Name, owner.Name, name, type, part));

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
    private void Flatten(List<IPropertySymbol> owners, INamedTypeSymbol otherType, bool forward)
    {
        foreach (var owner in owners)
        {
            if (!linked.Contains(owner) && !rules.IsUnlinked(owner) && MapFromName(owner) is null
                && FlatPath.Find(otherType, owner.Name, rules, compilation) is { } path)
            {
                linked.Add(owner);
                flats.Add(new FlatLink(forward, path, owner, IsNamed: false));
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
            if (!linked.Contains(root) && !rules.IsUnlinked(root))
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

    /// <summary>Takes the properties still without a partner that have a <c>[MapWith]</c>, when the mapping creates their type.</summary>
    private void Compute(List<IPropertySymbol> owners, INamedTypeSymbol ownerType, bool forward)
    {
        if (!rules.Goes(forward))
        {
            return;
        }

        foreach (var owner in owners)
        {
            if (!linked.Contains(owner) && !rules.IsUnlinked(owner) && MapFromName(owner) is null
                && ConverterAttribute.Read(ownerType, owner, compilation) is not null && CanFill(ownerType, owner))
            {
                linked.Add(owner);
                computed.Add((owner, forward));
            }
        }
    }

    /// <summary>True when creating a <paramref name="type"/> can give <paramref name="property"/> a value.</summary>
    private bool CanFill(INamedTypeSymbol type, IPropertySymbol property) =>
        TypeFacts.CanWrite(property, compilation)
        || TypeFacts.Constructors(type, compilation)?.Exists(c => c.Parameters.Any(
            p => string.Equals(p.Name, property.Name, StringComparison.OrdinalIgnoreCase))) == true;

    private void Pair(IPropertySymbol sourceProperty, IPropertySymbol targetProperty)
    {
        if (!linked.Contains(sourceProperty) && !linked.Contains(targetProperty))
        {
            linked.Add(sourceProperty);
            linked.Add(targetProperty);
            links.Add(new PropertyLink(sourceProperty, targetProperty));
        }
    }

    private void ReportUnmatched(List<IPropertySymbol> properties, INamedTypeSymbol owner, INamedTypeSymbol other)
    {
        foreach (var property in properties)
        {
            if (!linked.Contains(property) && !rules.IsUnlinked(property) && TypeFacts.CanWrite(property, compilation))
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.UnmatchedProperty, MemberClassifier.LocationOf(property, location), owner.Name, property.Name, other.Name)
                    with { Fix = FixHint.For(other, property.Name) });
            }
        }
    }
}
