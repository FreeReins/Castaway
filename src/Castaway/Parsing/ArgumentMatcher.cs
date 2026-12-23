using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Finds the value for each parameter of the constructor the generated code calls. A parameter takes its value
/// through the link of the destination property with the same name (ignoring case), so <c>[MapFrom]</c>,
/// <c>[MapWith]</c>, flattening and unflattening apply as they do to properties. A parameter with no property of its own
/// reads the source property with its name. A parameter left without a value is CAST014.
/// </summary>
internal static class ArgumentMatcher
{
    /// <summary>
    /// One request per parameter, in order, or null for a parameter with no value. A parameter for a
    /// property in <paramref name="made"/>, whose member is known already (an object unflattening rebuilds, a fixed
    /// value), gets null here and that member in <paramref name="madeArguments"/>, at the same index.
    /// The destination properties the constructor fills are added to <paramref name="filled"/>, so they aren't set
    /// again in the initializer.
    /// </summary>
    public static List<ConversionRequest?> Match(
        IMethodSymbol? constructor,
        INamedTypeSymbol fromType,
        INamedTypeSymbol toType,
        List<PropertyLink> links,
        List<FlatLink> flats,
        List<(IPropertySymbol Property, MemberMap Member)> made,
        PairRules rules,
        bool forward,
        Compilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        HashSet<IPropertySymbol> filled,
        out List<MemberMap?> madeArguments)
    {
        var result = new List<ConversionRequest?>();
        madeArguments = new List<MemberMap?>();
        if (constructor is null)
        {
            return result;
        }

        var toProperties = TypeFacts.Properties(toType);
        foreach (var parameter in constructor.Parameters)
        {
            var request = Find(parameter, fromType, toType, toProperties, links, flats, rules, forward, compilation, filled, out var reported);
            var property = TypeFacts.Named(toProperties, parameter.Name);
            if (request is null && property is not null && Made(made, property, parameter, compilation) is { } member)
            {
                madeArguments.Add(member);
                result.Add(null);
                continue;
            }

            madeArguments.Add(null);
            if (request is null && !reported)
            {
                var name = property?.Name ?? Capitalized(parameter.Name);
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.UnmatchedParameter,
                    MemberClassifier.LocationOf(parameter, location),
                    toType.Name,
                    parameter.Name,
                    fromType.Name,
                    name) with { Fix = FixHint.For(fromType, name) });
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
        PairRules rules,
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
                if (flat is not null && !rules.Skips(flat, forward))
                {
                    return flat.Request(fromType, toType, property, parameter.Type, isArgument: true, compilation);
                }

                reported = flat is null && !rules.IsUnlinked(property) && TypeFacts.CanWrite(property, compilation);
                return null;
            }

            var from = link.From(forward);
            return TypeFacts.CanRead(from, compilation) && !rules.Skips(link, forward)
                ? new ConversionRequest(fromType, from, toType, property, parameter.Type, link.Converter, link.ConverterMethod(forward), IsArgument: true)
                : null;
        }

        if (TypeFacts.Named(TypeFacts.Properties(fromType), parameter.Name) is { } source && !rules.IsUnlinked(source) && !rules.IsIgnored(source, forward) && TypeFacts.CanRead(source, compilation))
        {
            var converter = ConverterAttribute.Read(fromType, source, compilation);
            var method = forward ? converter?.ToMethod : converter?.FromMethod;
            return new ConversionRequest(fromType, source, toType, parameter, parameter.Type, converter, method, IsArgument: true);
        }

        return null;
    }

    /// <summary>The member already known for <paramref name="property"/>, as an argument, or null.</summary>
    private static MemberMap? Made(
        List<(IPropertySymbol Property, MemberMap Member)> made, IPropertySymbol property, IParameterSymbol parameter, Compilation compilation)
    {
        foreach (var (filled, member) in made)
        {
            if (SymbolEqualityComparer.Default.Equals(filled, property) && compilation.ClassifyCommonConversion(property.Type, parameter.Type).IsImplicit)
            {
                return member with { IsArgument = true };
            }
        }

        return null;
    }

    private static string Capitalized(string name) =>
        name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);
}
