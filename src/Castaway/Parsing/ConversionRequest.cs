using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// One value to convert: read <see cref="From"/> on one type, and write it to <see cref="To"/> on the other, either
/// a property or a constructor parameter.
/// </summary>
/// <param name="FromType">The type read from (the mapped type, which may inherit the property).</param>
/// <param name="From">The property read.</param>
/// <param name="ToType">The type written to.</param>
/// <param name="To">The property written, or the parameter of a constructor that has no property of its own.</param>
/// <param name="ToValueType">The type the value converts to: the property's, or the constructor parameter's.</param>
/// <param name="Converter">The <c>[MapWith]</c> converter for this link, if any.</param>
/// <param name="ConverterMethod">The method name the converter gives for this direction, if any.</param>
/// <param name="IsArgument">True when the value is passed to the constructor.</param>
internal sealed record ConversionRequest(
    INamedTypeSymbol FromType,
    IPropertySymbol From,
    INamedTypeSymbol ToType,
    ISymbol To,
    ITypeSymbol ToValueType,
    ConverterAttribute? Converter,
    string? ConverterMethod,
    bool IsArgument)
{
    public string FromLabel => $"{FromType.Name}.{From.Name}";

    public string ToLabel => To is IParameterSymbol ? $"{ToType.Name}({To.Name})" : $"{ToType.Name}.{To.Name}";
}
