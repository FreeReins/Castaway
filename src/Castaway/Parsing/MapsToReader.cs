using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Reads <c>[MapsTo]</c> in its two forms: <c>[MapsTo(typeof(Target))]</c> on the class mapped from, and
/// <c>[assembly: MapsTo(typeof(Source), typeof(Target))]</c> for types that can't have the attribute.
/// </summary>
internal static class MapsToReader
{
    /// <summary>Every <c>[MapsTo]</c> on <paramref name="symbol"/>, a class or the assembly, in source order.</summary>
    public static List<AttributeData> On(ISymbol symbol)
    {
        var result = new List<AttributeData>();
        foreach (var attribute in symbol.GetAttributes())
        {
            if (TypeFacts.IsNamed(attribute.AttributeClass, KnownNames.MapsTo))
            {
                result.Add(attribute);
            }
        }

        return result;
    }

    /// <summary>True for the assembly form, which names the source as well as the target.</summary>
    public static bool NamesSource(AttributeData attribute) => attribute.ConstructorArguments.Length == 2;

    /// <summary>The type mapped from, for the assembly form; null otherwise or when it doesn't compile.</summary>
    public static INamedTypeSymbol? Source(AttributeData attribute) =>
        NamesSource(attribute) ? Valid(AttributeReader.Argument(attribute, 0)) : null;

    /// <summary>The type mapped to, in either form; null when it doesn't compile.</summary>
    public static INamedTypeSymbol? Target(AttributeData attribute) =>
        Valid(AttributeReader.Argument(attribute, attribute.ConstructorArguments.Length - 1));

    /// <summary>The <c>Accessibility</c> set on <c>[MapsTo]</c> or <c>[MapperDefaults]</c>.</summary>
    public static MethodAccess Access(AttributeData attribute) =>
        (MethodAccess)(AttributeReader.Named(attribute, "Accessibility") as int? ?? 0);

    public static LocationInfo? LocationOf(AttributeData attribute) =>
        LocationInfo.From(attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation());

    /// <summary>The assembly-form attributes that map from <paramref name="source"/>, in source order.</summary>
    public static List<AttributeData> ForSource(List<AttributeData> assemblyAttributes, INamedTypeSymbol source)
    {
        var result = new List<AttributeData>();
        foreach (var attribute in assemblyAttributes)
        {
            if (SymbolEqualityComparer.Default.Equals(Source(attribute), source))
            {
                result.Add(attribute);
            }
        }

        return result;
    }

    private static INamedTypeSymbol? Valid(object? argument) =>
        argument is INamedTypeSymbol { TypeKind: not TypeKind.Error } type ? type : null;
}
