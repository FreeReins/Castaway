using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// A <c>[MapWith]</c> and the property it converts, e.g. <c>ProductEntity.Tags</c>: on the property, or on the assembly
/// with the property's type and name.
/// </summary>
internal sealed record ConverterAttribute(INamedTypeSymbol? Type, string? ToMethod, string? FromMethod, string OwnerLabel)
{
    /// <summary>The converter for <paramref name="property"/> of <paramref name="owner"/>, or null when it has none.</summary>
    public static ConverterAttribute? Read(INamedTypeSymbol owner, IPropertySymbol property, Compilation compilation)
    {
        var label = $"{owner.Name}.{property.Name}";
        if (AttributeReader.Find(property, KnownNames.MapWith) is { } attribute)
        {
            return IsAssemblyForm(attribute) ? null : Create(attribute, 0, label);
        }

        foreach (var candidate in compilation.Assembly.GetAttributes())
        {
            if (TypeFacts.IsNamed(candidate.AttributeClass, KnownNames.MapWith) && IsAssemblyForm(candidate) && Names(candidate, owner, property))
            {
                return Create(candidate, 2, label);
            }
        }

        return null;
    }

    /// <summary>The method that converts to the owner's property when the other type has none to pair it with.</summary>
    public string? ComputingMethod(bool forward) => forward ? ToMethod : FromMethod ?? ToMethod;

    /// <summary>Reports a <c>[MapWith]</c> on a property of <paramref name="type"/> in the assembly's form, or a second one.</summary>
    public static void CheckProperties(INamedTypeSymbol type, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        foreach (var property in TypeFacts.Properties(type))
        {
            var count = 0;
            foreach (var attribute in property.GetAttributes())
            {
                if (!TypeFacts.IsNamed(attribute.AttributeClass, KnownNames.MapWith))
                {
                    continue;
                }

                var problem = IsAssemblyForm(attribute)
                    ? "on a property it takes only the converter and its methods. Remove the type and the property's name, or move it to the assembly"
                    : count > 0 ? "the property already has one. Keep one of them" : null;
                count++;
                if (problem is not null)
                {
                    Report($"{type.Name}.{property.Name}", problem, MemberClassifier.LocationOf(property, location), diagnostics);
                }
            }
        }
    }

    /// <summary>
    /// Reports each of one file's <c>[assembly: MapWith]</c> attributes that names no property, one that doesn't
    /// exist, or one that has a converter already.
    /// </summary>
    public static ParseResult CheckAssembly(GeneratorAttributeSyntaxContext context)
    {
        var diagnostics = new List<DiagnosticInfo>();
        foreach (var attribute in context.Attributes)
        {
            if (AssemblyProblem(attribute, context.SemanticModel.Compilation) is { } problem)
            {
                Report("the assembly", problem, MapsToReader.LocationOf(attribute), diagnostics);
            }
        }

        return new ParseResult(EquatableArray<MappingModel>.Empty, new EquatableArray<DiagnosticInfo>([.. diagnostics]));
    }

    private static string? AssemblyProblem(AttributeData attribute, Compilation compilation)
    {
        if (!IsAssemblyForm(attribute))
        {
            return "it doesn't say which property it converts. Write [assembly: MapWith(typeof(Type), nameof(Type.Property), typeof(Converter), nameof(Converter.Method))]";
        }

        if (AttributeReader.Argument(attribute, 0) is not INamedTypeSymbol { TypeKind: not TypeKind.Error } type)
        {
            return null;
        }

        var name = AttributeReader.Argument(attribute, 1) as string ?? string.Empty;
        if (TypeFacts.Properties(type).Find(p => p.Name == name) is not { } property)
        {
            return $"{type.Name} has no property named {name}. Fix the name, or remove the attribute";
        }

        var isTaken = AttributeReader.Has(property, KnownNames.MapWith);
        foreach (var other in compilation.Assembly.GetAttributes())
        {
            // The first attribute for a property is the one used.
            if (other.ApplicationSyntaxReference?.GetSyntax() == attribute.ApplicationSyntaxReference?.GetSyntax())
            {
                break;
            }

            isTaken |= TypeFacts.IsNamed(other.AttributeClass, KnownNames.MapWith) && IsAssemblyForm(other) && Names(other, type, property);
        }

        return isTaken ? $"{type.Name}.{name} already has a [MapWith]. Keep one of them" : null;
    }

    private static void Report(string place, string problem, LocationInfo? location, List<DiagnosticInfo> diagnostics) =>
        diagnostics.Add(DiagnosticInfo.Create(Diagnostics.ConverterMisplaced, location, place, problem));

    /// <summary>True for <c>(type, property, converter, method)</c>, with or without a method for the way back.</summary>
    private static bool IsAssemblyForm(AttributeData attribute) => attribute.ConstructorArguments.Length >= 4;

    private static bool Names(AttributeData attribute, INamedTypeSymbol owner, IPropertySymbol property) =>
        AttributeReader.Argument(attribute, 1) as string == property.Name
        && AttributeReader.Argument(attribute, 0) is INamedTypeSymbol type
        && (SymbolEqualityComparer.Default.Equals(type, owner) || SymbolEqualityComparer.Default.Equals(type, property.ContainingType));

    private static ConverterAttribute Create(AttributeData attribute, int first, string label) => new(
        AttributeReader.Argument(attribute, first) as INamedTypeSymbol,
        AttributeReader.Argument(attribute, first + 1) as string,
        AttributeReader.Argument(attribute, first + 2) as string,
        label);
}
