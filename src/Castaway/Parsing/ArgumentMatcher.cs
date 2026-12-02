using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Finds the value for each parameter of the constructor the generated code calls. A parameter takes its value
/// through the link of the destination property with the same name (ignoring case), so <c>[MapFrom]</c>,
/// <c>[MapWith]</c> and flattening apply as they do to properties. A parameter with no property of its own reads the source
/// property with its name. A parameter left without a value is CAST014.
/// </summary>
internal static class ArgumentMatcher
{
    /// <summary>
    /// One request per parameter, in order, or null for a parameter with no value. The destination properties the
    /// constructor fills are added to <paramref name="filled"/>, so they aren't set again in the initializer.
    /// </summary>
    public static List<ConversionRequest?> Match(
        IMethodSymbol? constructor,
        INamedTypeSymbol fromType,
        INamedTypeSymbol toType,
        List<PropertyLink> links,
        List<FlatLink> flats,
        bool forward,
        Compilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        HashSet<IPropertySymbol> filled)
    {
        var result = new List<ConversionRequest?>();
        if (constructor is null)
        {
            return result;
        }

        var toProperties = TypeFacts.Properties(toType);
        foreach (var parameter in constructor.Parameters)
        {
            var request = Find(parameter, fromType, toType, toProperties, links, flats, forward, compilation, filled, out var reported);
            if (request is null && !reported)
            {
                var property = TypeFacts.Named(toProperties, parameter.Name);
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.UnmatchedParameter,
                    MemberClassifier.LocationOf(parameter, location),
                    toType.Name,
                    parameter.Name,
                    fromType.Name,
                    property?.Name ?? Capitalized(parameter.Name)));
            }

            result.Add(request);
        }

        return result;
    }

    /// <summary>
    /// The request for one parameter, or null. <paramref name="reported"/> is true when CAST001 already reports why:
    /// the parameter's property is settable, has no match and isn't ignored.
    /// </summary>
    private static ConversionRequest? Find(
        IParameterSymbol parameter,
        INamedTypeSymbol fromType,
        INamedTypeSymbol toType,
        List<IPropertySymbol> toProperties,
        List<PropertyLink> links,
        List<FlatLink> flats,
        bool forward,
        Compilation compilation,
        HashSet<IPropertySymbol> filled,
        out bool reported)
    {
        reported = false;
        var property = TypeFacts.Named(toProperties, parameter.Name);
        if (property is not null)
        {
            filled.Add(property);
            var link = links.Find(l => SymbolEqualityComparer.Default.Equals(l.To(forward), property));
            if (link is null)
            {
                var flat = flats.Find(f => f.Forward == forward && SymbolEqualityComparer.Default.Equals(f.To, property));
                if (flat is not null)
                {
                    return flat.Request(fromType, toType, property, parameter.Type, isArgument: true);
                }

                reported = !AttributeReader.Has(property, KnownNames.MapIgnore) && TypeFacts.CanWrite(property, compilation);
                return null;
            }

            var from = link.From(forward);
            return TypeFacts.CanRead(from, compilation)
                ? new ConversionRequest(fromType, from, toType, property, parameter.Type, link.Converter, link.ConverterMethod(forward), IsArgument: true)
                : null;
        }

        if (TypeFacts.Named(TypeFacts.Properties(fromType), parameter.Name) is { } source && TypeFacts.CanRead(source, compilation))
        {
            var converter = ConverterAttribute.Read(fromType, source);
            var method = forward ? converter?.ToMethod : converter?.FromMethod;
            return new ConversionRequest(fromType, source, toType, parameter, parameter.Type, converter, method, IsArgument: true);
        }

        return null;
    }

    private static string Capitalized(string name) =>
        name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);
}
