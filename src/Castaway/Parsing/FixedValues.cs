using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>
/// Finds the properties with <c>[MapValue]</c>, which get a constant when their type is created or updated and are
/// left out when it's read. A constant the property can't hold is CAST022.
/// </summary>
internal static class FixedValues
{
    /// <summary>
    /// One member per property of <paramref name="type"/> with a fixed value. <paramref name="isCreated"/> is false
    /// when the mapping never writes the type: then the values are only checked.
    /// </summary>
    public static List<(IPropertySymbol Property, MemberMap Member)> Build(
        INamedTypeSymbol type,
        IMethodSymbol? constructor,
        bool isCreated,
        PairRules rules,
        CSharpCompilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var result = new List<(IPropertySymbol, MemberMap)>();
        foreach (var property in TypeFacts.Properties(type))
        {
            var attribute = AttributeReader.Find(property, KnownNames.MapValue);
            if (attribute is null || attribute.ConstructorArguments.Length == 0 || rules.IsIgnored(property))
            {
                continue;
            }

            var value = attribute.ConstructorArguments[0];
            var canSet = TypeFacts.CanWrite(property, compilation) || HasParameter(constructor, property);
            var problem = Problem(value, property, compilation)
                ?? (isCreated && !canSet ? $"{type.Name}.{property.Name} can't be set. Give it a set accessor, or remove [MapValue]" : null);
            if (problem is not null)
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.ValueInvalid, MemberClassifier.LocationOf(property, location), $"{type.Name}.{property.Name}", problem));
                continue;
            }

            result.Add((property, MemberMap.Of(property.Name, MemberKind.Constant) with
            {
                CanUpdate = TypeFacts.CanUpdate(type, property, compilation),
                IsRequired = property.IsRequired,
                Literal = ConstantWriter.AsDecimal(value, property.Type) ?? ConstantWriter.Write(value),
            }));
        }

        return result;
    }

    private static bool HasParameter(IMethodSymbol? constructor, IPropertySymbol property) =>
        constructor is not null && constructor.Parameters.Any(p => string.Equals(p.Name, property.Name, System.StringComparison.OrdinalIgnoreCase));

    /// <summary>Why the property can't take the value, or null when it can.</summary>
    private static string? Problem(TypedConstant value, IPropertySymbol property, CSharpCompilation compilation)
    {
        var name = $"{property.ContainingType.Name}.{property.Name}";
        var wanted = TypeFacts.Display(property.Type);
        if (value.Kind is TypedConstantKind.Array or TypedConstantKind.Type or TypedConstantKind.Error)
        {
            return $"the value isn't a simple constant. {Advice(property.Type)}";
        }

        if (value.IsNull)
        {
            return TypeFacts.IsNullable(property.Type) ? null : $"{name} can't hold null. Make it nullable, or give a value";
        }

        if (ConstantWriter.AsDecimal(value, property.Type) is not null)
        {
            return null;
        }

        var conversion = compilation.ClassifyConversion(value.Type!, property.Type);
        return (conversion.IsImplicit && !conversion.IsUserDefined) || (value.Value is int number && Fits(number, TypeFacts.Core(property.Type).SpecialType))
            ? null
            : $"{name} is {wanted}, and the value is {TypeFacts.Display(value.Type!)}. {Advice(property.Type)}";
    }

    /// <summary>What to write instead. [MapValue] holds simple constants, so other types need a method.</summary>
    private static string Advice(ITypeSymbol type)
    {
        var core = TypeFacts.Core(type);
        if (core.SpecialType == SpecialType.System_Decimal)
        {
            return "Use a number a decimal can hold, such as 1.5";
        }

        return core.TypeKind == TypeKind.Enum || core.SpecialType is (>= SpecialType.System_Boolean and <= SpecialType.System_UInt64)
                or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_String
            ? $"Use a constant of type {TypeFacts.Display(type)}"
            : "[MapValue] can't hold that type, so use [MapWith] with a method that returns the value";
    }

    /// <summary>An <c>int</c> constant converts to a smaller or unsigned type that can hold it, as it does in code.</summary>
    private static bool Fits(int value, SpecialType type) => type switch
    {
        SpecialType.System_SByte => value is >= sbyte.MinValue and <= sbyte.MaxValue,
        SpecialType.System_Byte => value is >= byte.MinValue and <= byte.MaxValue,
        SpecialType.System_Int16 => value is >= short.MinValue and <= short.MaxValue,
        SpecialType.System_UInt16 => value is >= ushort.MinValue and <= ushort.MaxValue,
        SpecialType.System_UInt32 or SpecialType.System_UInt64 => value >= 0,
        _ => false,
    };
}
