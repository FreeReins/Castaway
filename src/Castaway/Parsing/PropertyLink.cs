using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// A property on the class with <c>[MapsTo]</c> and its partner on the target, with the <c>[MapWith]</c> on either
/// of them. Used only while parsing, never cached.
/// </summary>
internal sealed record PropertyLink(IPropertySymbol Source, IPropertySymbol Target, ConverterAttribute? Converter = null)
{
    /// <summary>The property read when mapping this way.</summary>
    public IPropertySymbol From(bool forward) => forward ? Source : Target;

    /// <summary>The property written when mapping this way.</summary>
    public IPropertySymbol To(bool forward) => forward ? Target : Source;

    /// <summary>The converter's method for this way.</summary>
    public string? ConverterMethod(bool forward) => forward ? Converter?.ToMethod : Converter?.FromMethod;
}
