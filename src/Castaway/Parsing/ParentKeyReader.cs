using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>
/// Reads the <c>[MapFromParent]</c> properties of a type nested in the one being created. One that can't be filled
/// from it is CAST025.
/// </summary>
internal static class ParentKeyReader
{
    /// <summary><paramref name="member"/> with the keys its nested objects take from the object it's a member of.</summary>
    public static MemberMap Apply(
        MemberMap member,
        ConversionRequest request,
        ITypeSymbol nested,
        CSharpCompilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        if (TypeFacts.Core(nested) is not INamedTypeSymbol child)
        {
            return member;
        }

        var keys = new List<ParentKey>();
        foreach (var property in TypeFacts.Properties(child))
        {
            if (AttributeReader.Find(property, KnownNames.MapFromParent) is not { } attribute)
            {
                continue;
            }

            var name = AttributeReader.Argument(attribute, 0) as string ?? string.Empty;
            if (Problem(child, property, name, request, compilation) is { } problem)
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.ParentKeyInvalid, MemberClassifier.LocationOf(property, location), $"{child.Name}.{property.Name}", request.ToLabel, problem));
            }
            else
            {
                keys.Add(new ParentKey(property.Name, name));
            }
        }

        return keys.Count == 0 ? member : member with { ParentKeys = new EquatableArray<ParentKey>([.. keys]) };
    }

    private static string? Problem(
        INamedTypeSymbol child, IPropertySymbol property, string name, ConversionRequest request, CSharpCompilation compilation)
    {
        var parent = request.ToType;
        var from = TypeFacts.Properties(parent).Find(p => p.Name == name);
        if (from is null || !TypeFacts.CanRead(from, compilation))
        {
            return $"{parent.Name} has no property named {name}. Fix the name, or use [MapIgnore] and set it yourself";
        }

        if (!TypeFacts.CanUpdate(child, property, compilation))
        {
            return child.IsReferenceType
                ? $"{child.Name}.{property.Name} is set after the object is created, and it has no set accessor. Give it one"
                : $"{child.Name} is a struct, and a copy would be changed. Make it a class";
        }

        if (request.To is not IPropertySymbol holder || !TypeFacts.CanRead(holder, compilation))
        {
            return $"{request.ToLabel} can't be read back. Give it a property with a get accessor";
        }

        var types = compilation.ClassifyConversion(from.Type, property.Type);
        return types.IsImplicit && !TypeFacts.LosesNull(from.Type, property.Type, compilation)
            ? null
            : $"{parent.Name}.{name} is {TypeFacts.Display(from.Type)} and {child.Name}.{property.Name} is {TypeFacts.Display(property.Type)}. Give them the same type";
    }
}
