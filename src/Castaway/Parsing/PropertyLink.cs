using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// A property on the class with <c>[MapsTo]</c> and its partner on the target. Used only while parsing, never
/// cached.
/// </summary>
internal sealed record PropertyLink(IPropertySymbol Source, IPropertySymbol Target);
