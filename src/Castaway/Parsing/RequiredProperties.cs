using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Finds the <c>required</c> properties a mapping leaves out of the type it creates. The object can't be created
/// without them, so each is CAST029. One left out by mistake already has an error of its own.
/// </summary>
internal static class RequiredProperties
{
    private const string SetsRequiredMembers = "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute";

    /// <summary>
    /// Reports them, and adds a placeholder for each to <paramref name="members"/>, so the error is the only one.
    /// <paramref name="dropped"/> are the links with a side the mapping leaves out.
    /// </summary>
    public static void Check(
        INamedTypeSymbol type,
        IMethodSymbol? constructor,
        List<MemberMap> members,
        List<PropertyLink> links,
        List<PropertyLink> dropped,
        PairRules rules,
        bool forward,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var called = constructor ?? type.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length == 0);
        if (called is not null && AttributeReader.Has(called, SetsRequiredMembers))
        {
            return;
        }

        foreach (var property in TypeFacts.Properties(type))
        {
            if (property.IsRequired && !members.Exists(m => m.DestinationName == property.Name) && IsLeftOut(property))
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.RequiredLeftOut, MemberClassifier.LocationOf(property, location), type.Name, property.Name));
                members.Add(MemberMap.Of(property.Name, MemberKind.Missing) with { IsRequired = true });
            }
        }

        bool IsLeftOut(IPropertySymbol property)
        {
            if (rules.Inputs.Contains(property.Name) || AttributeReader.Has(property, KnownNames.MapValue))
            {
                return false;
            }

            return rules.IsIgnored(property, forward)
                || AttributeReader.Has(property, KnownNames.MapFromParent)
                || dropped.Exists(link => Fills(link, property))
                || links.Exists(link => Fills(link, property) && rules.Skips(link, forward));
        }

        bool Fills(PropertyLink link, IPropertySymbol property) => SymbolEqualityComparer.Default.Equals(link.To(forward), property);
    }
}
