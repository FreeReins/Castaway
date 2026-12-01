using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>One direction of one link: read <see cref="From"/> on one type, write <see cref="To"/> on the other.</summary>
/// <param name="FromType">The type read from (the mapped type, which may inherit the property).</param>
/// <param name="From">The property read.</param>
/// <param name="ToType">The type written to.</param>
/// <param name="To">The property written.</param>
/// <param name="Converter">The <c>[MapWith]</c> converter for this link, if any.</param>
/// <param name="ConverterMethod">The method name the converter gives for this direction, if any.</param>
internal sealed record ConversionRequest(
    INamedTypeSymbol FromType,
    IPropertySymbol From,
    INamedTypeSymbol ToType,
    IPropertySymbol To,
    ConverterAttribute? Converter,
    string? ConverterMethod)
{
    public string FromLabel => $"{FromType.Name}.{From.Name}";

    public string ToLabel => $"{ToType.Name}.{To.Name}";
}
