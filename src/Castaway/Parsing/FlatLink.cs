using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// A property filled by flattening: <c>OrderDto.CustomerName</c> reads <c>Customer.Name</c> on the other type. On
/// the way back, <c>Customer</c> is rebuilt from it when nothing else fills it (<see cref="Unflattener"/>). Used only
/// while parsing, never cached.
/// </summary>
/// <param name="Forward">True when it fills a property of the target, false when it fills one of the class with <c>[MapsTo]</c>.</param>
/// <param name="Path">The properties read, from the mapped type's own property (the root) to the value (the leaf).</param>
/// <param name="To">The property filled.</param>
/// <param name="IsNamed">True when <c>[MapFrom]</c> names the path, false when the property's name spells it.</param>
/// <param name="Unflattens">True when no other property fills the root on the way back, so this value rebuilds it.</param>
internal sealed record FlatLink(bool Forward, IReadOnlyList<IPropertySymbol> Path, IPropertySymbol To, bool IsNamed, bool Unflattens = false)
{
    public IPropertySymbol Root => Path[0];

    /// <summary>The request to fill <paramref name="to"/> (the property, or its constructor parameter) from the path.</summary>
    public ConversionRequest Request(INamedTypeSymbol fromType, INamedTypeSymbol toType, ISymbol to, ITypeSymbol valueType, bool isArgument, Compilation compilation)
    {
        var converter = ConverterAttribute.Read(toType, To, compilation);
        var through = new List<IPropertySymbol>(Path);
        var leaf = through[through.Count - 1];
        through.RemoveAt(through.Count - 1);
        return new ConversionRequest(
            fromType, leaf, toType, to, valueType, converter, Forward ? converter?.ToMethod : converter?.FromMethod, isArgument, through);
    }
}
