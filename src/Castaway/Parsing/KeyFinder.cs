using System;
using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Finds the property that identifies the objects of a type, the way Entity Framework Core does by convention: the
/// one property with <c>[Key]</c>, otherwise <c>Id</c> or <c>&lt;Type&gt;Id</c>, ignoring case.
/// </summary>
internal static class KeyFinder
{
    private const string KeyAttribute = "System.ComponentModel.DataAnnotations.KeyAttribute";

    /// <summary>
    /// The key of <paramref name="type"/>, or null when it has none, has more than one <c>[Key]</c>, is a
    /// <c>Nullable&lt;T&gt;</c>, or isn't copied from the source as it is by one of <paramref name="members"/>.
    /// </summary>
    public static ItemKey? Find(INamedTypeSymbol type, List<MemberMap> members, Compilation compilation)
    {
        var property = KeyProperty(type);
        if (property is null
            || !TypeFacts.CanRead(property, compilation)
            || property.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return null;
        }

        foreach (var member in members)
        {
            if (member.DestinationName == property.Name && member is { Kind: MemberKind.Direct, IsArgument: false, NullGuards.Count: 0 })
            {
                return new ItemKey(member.SourceName, property.Name, TypeFacts.NonNullCodeName(property.Type), property.Type.IsReferenceType);
            }
        }

        return null;
    }

    private static IPropertySymbol? KeyProperty(INamedTypeSymbol type)
    {
        var properties = Properties(type);
        IPropertySymbol? marked = null;
        foreach (var property in properties)
        {
            foreach (var attribute in property.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() == KeyAttribute)
                {
                    if (marked is not null)
                    {
                        return null;
                    }

                    marked = property;
                }
            }
        }

        return marked ?? Named(properties, "Id") ?? Named(properties, type.Name + "Id");
    }

    private static IPropertySymbol? Named(List<IPropertySymbol> properties, string name)
    {
        foreach (var property in properties)
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return property;
            }
        }

        return null;
    }

    /// <summary>The type's instance properties, its own first, then inherited ones it doesn't hide.</summary>
    private static List<IPropertySymbol> Properties(INamedTypeSymbol type)
    {
        var result = new List<IPropertySymbol>();
        var names = new HashSet<string>();
        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol { IsStatic: false, IsIndexer: false } property && names.Add(property.Name))
                {
                    result.Add(property);
                }
            }
        }

        return result;
    }
}
