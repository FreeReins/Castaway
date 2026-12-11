using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>
/// Fills the properties with <c>[MapWith]</c> that have no partner on the other type: their method takes the whole
/// object mapped from (<c>HasKey = Conv.HasKey(source)</c>). One with no such method is CAST003.
/// </summary>
internal static class ComputedValues
{
    /// <summary>One member per property of <paramref name="toType"/> in <paramref name="computed"/>.</summary>
    public static List<(IPropertySymbol Property, MemberMap Member)> Build(
        INamedTypeSymbol fromType,
        INamedTypeSymbol toType,
        List<(IPropertySymbol Property, bool Forward)> computed,
        PairRules rules,
        bool forward,
        CSharpCompilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var result = new List<(IPropertySymbol, MemberMap)>();
        foreach (var (property, fillsForward) in computed)
        {
            if (fillsForward != forward || rules.IsIgnored(property, forward)
                || ConverterAttribute.Read(toType, property, compilation) is not { } converter)
            {
                continue;
            }

            var name = converter.ComputingMethod(forward) ?? string.Empty;
            if (MemberClassifier.ConverterMethod(converter, name, fromType, property.Type, compilation) is { } method)
            {
                result.Add((property, MemberMap.Of(property.Name, MemberKind.Converter) with
                {
                    Converter = method,
                    CanUpdate = TypeFacts.CanUpdate(toType, property, compilation),
                    IsRequired = property.IsRequired,
                }));
            }
            else
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.ConverterInvalid,
                    MemberClassifier.LocationOf(property, location),
                    converter.OwnerLabel,
                    converter.Type?.Name ?? "?",
                    name,
                    fromType.Name,
                    TypeFacts.Display(property.Type)));
            }
        }

        return result;
    }
}
