using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>
/// The way back from flattening: rebuilds <c>Customer</c> from <c>CustomerName</c> and <c>CustomerAddressCity</c>
/// as <c>new Customer { Name = ..., Address = new Address { City = ... } }</c>. Each object on the way is created
/// with an object initializer, so it needs a constructor without parameters. A path with a property that can't be
/// set is left out; a root that nothing can rebuild is CAST015. Values the flattened type doesn't carry keep the
/// defaults of the objects created.
/// </summary>
internal sealed class Unflattener
{
    private readonly INamedTypeSymbol fromType;
    private readonly CSharpCompilation compilation;
    private readonly LocationInfo? location;
    private readonly List<DiagnosticInfo> diagnostics;
    private string? problem;

    private Unflattener(INamedTypeSymbol fromType, CSharpCompilation compilation, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        this.fromType = fromType;
        this.compilation = compilation;
        this.location = location;
        this.diagnostics = diagnostics;
    }

    /// <summary>
    /// One member per root of <paramref name="toType"/> that the method mapping <paramref name="fromType"/> to it
    /// rebuilds, in the order the flattened links name them. A root that can't be rebuilt is reported (CAST015) when
    /// the method would fill it: it's settable, or <paramref name="constructor"/> has a parameter for it.
    /// </summary>
    public static List<(IPropertySymbol Root, MemberMap Member)> Build(
        INamedTypeSymbol fromType,
        INamedTypeSymbol toType,
        IMethodSymbol? constructor,
        List<FlatLink> flats,
        bool forward,
        CSharpCompilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var result = new List<(IPropertySymbol, MemberMap)>();
        foreach (var group in Groups(flats, forward))
        {
            var root = group[0].Root;
            var unflattener = new Unflattener(fromType, compilation, location, diagnostics);
            var member = unflattener.Rebuild(toType, root, group, 0);
            if (member is not null)
            {
                result.Add((root, member));
            }
            else if (unflattener.problem is { } reason && (TypeFacts.CanWrite(root, compilation) || HasParameter(constructor, root)))
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.FlattenedOneWay,
                    MemberClassifier.LocationOf(root, location),
                    toType.Name,
                    root.Name,
                    fromType.Name,
                    group[0].To.Name,
                    reason,
                    forward ? "From" : "To"));
            }
        }

        return result;
    }

    /// <summary>The links that rebuild a root this way, one list per root.</summary>
    private static List<List<FlatLink>> Groups(List<FlatLink> flats, bool forward)
    {
        var groups = new List<List<FlatLink>>();
        foreach (var flat in flats)
        {
            if (!flat.Unflattens || flat.Forward == forward)
            {
                continue;
            }

            var group = groups.Find(g => SymbolEqualityComparer.Default.Equals(g[0].Root, flat.Root));
            if (group is null)
            {
                groups.Add(new List<FlatLink> { flat });
            }
            else
            {
                group.Add(flat);
            }
        }

        return groups;
    }

    private static bool HasParameter(IMethodSymbol? constructor, IPropertySymbol property) =>
        constructor is not null
        && constructor.Parameters.Any(p => string.Equals(p.Name, property.Name, System.StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The member that creates <paramref name="property"/> of <paramref name="owner"/> from <paramref name="flats"/>,
    /// whose paths all pass through it at <paramref name="depth"/>, or null with <see cref="problem"/> set.
    /// </summary>
    private MemberMap? Rebuild(INamedTypeSymbol owner, IPropertySymbol property, List<FlatLink> flats, int depth)
    {
        var type = (INamedTypeSymbol)property.Type;
        var constructors = TypeFacts.Constructors(type, compilation);
        if (constructors is not { Count: 0 })
        {
            problem ??= constructors is null ? $"{type.Name} can't be created" : $"{type.Name} has no constructor without parameters";
            return null;
        }

        var parts = new List<MemberMap>();
        foreach (var flat in flats)
        {
            if (!CanSet(flat, depth))
            {
                continue;
            }

            var next = flat.Path[depth + 1];
            if (depth + 2 == flat.Path.Count)
            {
                if (Leaf(type, next, flat) is { } leaf)
                {
                    parts.Add(leaf);
                }
            }
            else if (!parts.Exists(p => p.DestinationName == next.Name) && !IsLeaf(flats, next, depth + 1))
            {
                var through = flats.FindAll(f => f.Path.Count > depth + 2 && SymbolEqualityComparer.Default.Equals(f.Path[depth + 1], next));
                if (Rebuild(type, next, through, depth + 1) is { } nested)
                {
                    parts.Add(nested);
                }
            }
        }

        return parts.Count == 0 ? null : new MemberMap(
            DestinationName: property.Name,
            SourceName: string.Empty,
            Kind: MemberKind.Unflattened,
            IsArgument: false,
            CanUpdate: owner.IsReferenceType && property.SetMethod is { IsInitOnly: false } setter
                && compilation.IsSymbolAccessibleWithin(setter, compilation.Assembly),
            Converter: null,
            Enum: null,
            Builtin: null,
            SourceShape: CollectionShape.None,
            DestinationShape: CollectionShape.None,
            SourceTypeName: null,
            SourceItemKey: null,
            SourceItemName: null,
            DestinationItemKey: null,
            DestinationItemName: TypeFacts.NonNullCodeName(type),
            CheckNull: false,
            CheckItemNull: false,
            NullGuards: EquatableArray<string>.Empty,
            GuardTypeName: null,
            Parts: new EquatableArray<MemberMap>([.. parts]),
            Labels: new MemberLabels(fromType.Name, fromType.Name, $"{owner.Name}.{property.Name}", type.Name),
            Location: MemberClassifier.LocationOf(property, location));
    }

    /// <summary>True when every property after <paramref name="depth"/> on the path can be set, or sets the first that can't as the problem.</summary>
    private bool CanSet(FlatLink flat, int depth)
    {
        for (var i = depth + 1; i < flat.Path.Count; i++)
        {
            if (!TypeFacts.CanWrite(flat.Path[i], compilation))
            {
                problem ??= $"{flat.Path[i - 1].Type.Name}.{flat.Path[i].Name} can't be set";
                return false;
            }
        }

        return true;
    }

    /// <summary>True when a link ends at <paramref name="property"/>: it sets the whole object, so paths through it are left out.</summary>
    private static bool IsLeaf(List<FlatLink> flats, IPropertySymbol property, int depth) =>
        flats.Exists(f => f.Path.Count == depth + 1 && SymbolEqualityComparer.Default.Equals(f.Path[depth], property));

    /// <summary>The value of <paramref name="leaf"/> on the object created, read from the flattened property.</summary>
    private MemberMap? Leaf(INamedTypeSymbol owner, IPropertySymbol leaf, FlatLink flat)
    {
        var converter = ConverterAttribute.Read(fromType, flat.To);
        var method = flat.Forward ? converter?.FromMethod : converter?.ToMethod;
        var request = new ConversionRequest(fromType, flat.To, owner, leaf, leaf.Type, converter, method, IsArgument: false);
        return MemberClassifier.Classify(request, compilation, MemberClassifier.LocationOf(flat.To, location), diagnostics);
    }
}
