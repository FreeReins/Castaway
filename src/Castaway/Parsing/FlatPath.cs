using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Finds the properties a flattened name reads: <c>CustomerName</c> is <c>Customer.Name</c>, and
/// <c>CustomerAddressCity</c> is <c>Customer.Address.City</c>. The longest property name that starts the rest wins.
/// </summary>
internal static class FlatPath
{
    /// <summary>How many properties deep a path goes. It stops a type that refers to itself from looping.</summary>
    private const int MaxDepth = 4;

    /// <summary>
    /// The path for <paramref name="name"/> on <paramref name="type"/>, at least two properties long, or null when
    /// there's none. A root with <c>[MapIgnore]</c> isn't used.
    /// </summary>
    public static List<IPropertySymbol>? Find(INamedTypeSymbol type, string name, Compilation compilation)
    {
        var path = new List<IPropertySymbol>();
        return Search(type, name, compilation, path) ? path : null;
    }

    private static bool Search(INamedTypeSymbol type, string rest, Compilation compilation, List<IPropertySymbol> path)
    {
        var properties = TypeFacts.Properties(type);
        if (path.Count > 0 && properties.Find(p => p.Name == rest) is { } leaf && TypeFacts.CanRead(leaf, compilation))
        {
            path.Add(leaf);
            return true;
        }

        if (path.Count == MaxDepth - 1)
        {
            return false;
        }

        properties.Sort((a, b) => b.Name.Length.CompareTo(a.Name.Length));
        foreach (var property in properties)
        {
            if (rest.Length > property.Name.Length
                && rest.StartsWith(property.Name, System.StringComparison.Ordinal)
                && CanPassThrough(property, compilation)
                && (path.Count > 0 || !AttributeReader.Has(property, KnownNames.MapIgnore)))
            {
                path.Add(property);
                if (Search((INamedTypeSymbol)property.Type, rest.Substring(property.Name.Length), compilation, path))
                {
                    return true;
                }

                path.RemoveAt(path.Count - 1);
            }
        }

        return false;
    }

    /// <summary>
    /// True for a readable property whose value has properties to read: a class or a struct, but not a string, a
    /// collection or a <c>Nullable&lt;T&gt;</c>.
    /// </summary>
    private static bool CanPassThrough(IPropertySymbol property, Compilation compilation) =>
        property.Type is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct or TypeKind.Interface } type
        && type.SpecialType == SpecialType.None
        && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
        && TypeFacts.Shape(type, out _) == CollectionShape.None
        && TypeFacts.CanRead(property, compilation);
}
