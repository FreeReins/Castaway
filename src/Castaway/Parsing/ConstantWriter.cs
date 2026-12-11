using System;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>Writes the constant given to an attribute as C# of the same value and type.</summary>
internal static class ConstantWriter
{
    public static string Write(TypedConstant constant)
    {
        if (constant.IsNull)
        {
            return "null";
        }

        if (constant is { Kind: TypedConstantKind.Enum, Type: INamedTypeSymbol type })
        {
            return Enum(type, constant.Value!);
        }

        return Primitive(constant.Value!);
    }

    /// <summary>
    /// <c>1.5M</c> for a <c>double</c> or <c>float</c> given for a <c>decimal</c> property, since an attribute can't
    /// hold a <c>decimal</c>; null for any other value or <paramref name="type"/>, and for a number out of its range.
    /// </summary>
    public static string? AsDecimal(TypedConstant constant, ITypeSymbol type)
    {
        if (TypeFacts.Core(type).SpecialType != SpecialType.System_Decimal || constant.Kind != TypedConstantKind.Primitive)
        {
            return null;
        }

        try
        {
            decimal? number = constant.Value switch
            {
                double value => (decimal)value,
                float value => (decimal)value,
                _ => null,
            };
            return number is { } known ? known.ToString(CultureInfo.InvariantCulture) + "M" : null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    /// <summary>The member with this value, or a cast for a value with no name, such as two flags together.</summary>
    private static string Enum(INamedTypeSymbol type, object value)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol { HasConstantValue: true } field && Equals(field.ConstantValue, value))
            {
                var escape = SyntaxFacts.GetKeywordKind(field.Name) == SyntaxKind.None ? string.Empty : "@";
                return $"{TypeFacts.CodeName(type)}.{escape}{field.Name}";
            }
        }

        return $"({TypeFacts.CodeName(type)})({Primitive(value)})";
    }

    private static string Primitive(object value) => value switch
    {
        bool flag => flag ? "true" : "false",
        string text => SymbolDisplay.FormatLiteral(text, quote: true),
        char letter => SymbolDisplay.FormatLiteral(letter, quote: true),
        double number => Floating(number, number.ToString("R", CultureInfo.InvariantCulture) + "D", "double"),
        float number => Floating(number, number.ToString("R", CultureInfo.InvariantCulture) + "F", "float"),
        long number => number.ToString(CultureInfo.InvariantCulture) + "L",
        ulong number => number.ToString(CultureInfo.InvariantCulture) + "UL",
        uint number => number.ToString(CultureInfo.InvariantCulture) + "U",
        byte number => $"(byte){number}",
        sbyte number => $"(sbyte)({number.ToString(CultureInfo.InvariantCulture)})",
        short number => $"(short)({number.ToString(CultureInfo.InvariantCulture)})",
        ushort number => $"(ushort){number}",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    private static string Floating(double value, string literal, string type) =>
        double.IsNaN(value) ? type + ".NaN"
        : double.IsPositiveInfinity(value) ? type + ".PositiveInfinity"
        : double.IsNegativeInfinity(value) ? type + ".NegativeInfinity"
        : literal;
}
