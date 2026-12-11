using System;
using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>
/// Turns the properties named in <c>Inputs</c> on <c>[MapsTo]</c> into parameters of the methods that fill them. One
/// that can't be a parameter is CAST027.
/// </summary>
internal static class InputValues
{
    /// <summary>The names the generated methods use themselves.</summary>
    private static readonly string[] Taken = ["source", "destination", "result", "mapped", "references", "item"];

    /// <summary>One member per input that is a property of <paramref name="type"/>, the type created, in the order named.</summary>
    public static List<(IPropertySymbol Property, MemberMap Member)> Build(
        INamedTypeSymbol type,
        IMethodSymbol? constructor,
        PairRules rules,
        CSharpCompilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        out EquatableArray<MethodInput> inputs)
    {
        var result = new List<(IPropertySymbol, MemberMap)>();
        var parameters = new List<MethodInput>();
        var properties = TypeFacts.Properties(type);
        foreach (var name in rules.Inputs)
        {
            if (properties.Find(p => p.Name == name) is not { } property)
            {
                continue;
            }

            if (Problem(type, property, constructor, rules, compilation) is { } problem)
            {
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.InputInvalid, location, $"{type.Name}.{name}", problem));
                continue;
            }

            var parameter = ParameterName(name);
            parameters.Add(new MethodInput(TypeFacts.CodeName(property.Type), parameter));
            result.Add((property, MemberMap.Of(name, MemberKind.Input) with
            {
                CanUpdate = TypeFacts.CanUpdate(type, property, compilation),
                IsRequired = property.IsRequired,
                Literal = parameter,
            }));
        }

        inputs = new EquatableArray<MethodInput>([.. parameters]);
        return result;
    }

    /// <summary>The first type of an input among <paramref name="values"/> that isn't public, or null.</summary>
    public static ITypeSymbol? HiddenType(List<(IPropertySymbol Property, MemberMap Member)> values)
    {
        foreach (var (property, member) in values)
        {
            if (member.Kind == MemberKind.Input && !TypeFacts.IsPublicThroughout(property.Type))
            {
                return property.Type;
            }
        }

        return null;
    }

    private static string? Problem(
        INamedTypeSymbol type, IPropertySymbol property, IMethodSymbol? constructor, PairRules rules, Compilation compilation)
    {
        if (rules.IsIgnored(property))
        {
            return "it's left out with Ignore or [MapIgnore]. Keep one of them";
        }

        foreach (var name in new[] { KnownNames.MapValue, KnownNames.MapFromParent, KnownNames.MapFrom, KnownNames.MapWith })
        {
            if (AttributeReader.Has(property, name))
            {
                return $"[{KnownNames.Short(name)}] already says where its value comes from. Keep one of them";
            }
        }

        if (!TypeFacts.CanWrite(property, compilation)
            && constructor?.Parameters.Any(p => string.Equals(p.Name, property.Name, StringComparison.OrdinalIgnoreCase)) != true)
        {
            return "it can't be set. Give it a set accessor, or remove it from Inputs";
        }

        // ToB(A source, B parent) would look the same as ToB(A source, B destination), which updates a B.
        return rules.Inputs.Count == 1 && SymbolEqualityComparer.Default.Equals(property.Type, type)
            ? $"it's a {type.Name} itself, so the method would look like the one that updates a {type.Name}. Leave it out with Ignore, and set it yourself"
            : null;
    }

    /// <summary><c>userName</c> for <c>UserName</c>, kept apart from keywords and the names the methods use.</summary>
    private static string ParameterName(string name)
    {
        var parameter = char.ToLowerInvariant(name[0]) + name.Substring(1);
        if (Taken.Contains(parameter) || (parameter.StartsWith("item", StringComparison.Ordinal) && parameter.Skip(4).All(char.IsDigit)))
        {
            return parameter + "Value";
        }

        return SyntaxFacts.GetKeywordKind(parameter) == SyntaxKind.None ? parameter : "@" + parameter;
    }
}
