using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>Finds Castaway's attributes on symbols and reads their arguments.</summary>
internal static class AttributeReader
{
    public static AttributeData? Find(ISymbol symbol, string metadataName)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (TypeFacts.IsNamed(attribute.AttributeClass, metadataName))
            {
                return attribute;
            }
        }

        return null;
    }

    public static bool Has(ISymbol symbol, string metadataName) => Find(symbol, metadataName) is not null;

    /// <summary>The constructor argument at <paramref name="index"/>, or null when there isn't one.</summary>
    public static object? Argument(AttributeData? attribute, int index) =>
        attribute is not null && attribute.ConstructorArguments.Length > index
            ? attribute.ConstructorArguments[index].Value
            : null;

    /// <summary>The value of the named argument <c>Name = value</c>, or null when it isn't set.</summary>
    public static object? Named(AttributeData? attribute, string name)
    {
        if (attribute is null)
        {
            return null;
        }

        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name)
            {
                return argument.Value.Value;
            }
        }

        return null;
    }

    /// <summary>The names in the argument <c>Name = new[] { ... }</c>, in order; none when it isn't set.</summary>
    public static List<string> Names(AttributeData attribute, string name)
    {
        var result = new List<string>();
        foreach (var argument in attribute.NamedArguments)
        {
            if (argument.Key == name && argument.Value is { Kind: TypedConstantKind.Array, IsNull: false } array)
            {
                foreach (var item in array.Values)
                {
                    result.Add(item.Value as string ?? string.Empty);
                }
            }
        }

        return result;
    }
}
