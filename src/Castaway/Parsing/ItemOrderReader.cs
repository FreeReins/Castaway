using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>Reads <c>[MapOrderBy]</c> on a collection property. One that can't order the items is CAST024.</summary>
internal static class ItemOrderReader
{
    /// <summary>The order to read <paramref name="property"/>'s items in, or null when there's none or it's reported.</summary>
    public static ItemOrder? Read(
        INamedTypeSymbol owner, IPropertySymbol property, Compilation compilation, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        var attribute = AttributeReader.Find(property, KnownNames.MapOrderBy);
        if (attribute is null)
        {
            return null;
        }

        var name = AttributeReader.Argument(attribute, 0) as string ?? string.Empty;
        if (Problem(property, name, compilation) is { } problem)
        {
            Report(owner, property, problem, location, diagnostics);
            return null;
        }

        return new ItemOrder(name, AttributeReader.Named(attribute, "Descending") is true);
    }

    /// <summary>
    /// <paramref name="member"/> reading its items in order, when the property it reads says so. A value that isn't
    /// copied or mapped item by item can't be ordered.
    /// </summary>
    public static MemberMap Apply(
        MemberMap member, ConversionRequest request, Compilation compilation, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        if (Read(request.From.ContainingType, request.From, compilation, location, diagnostics) is not { } order)
        {
            return member;
        }

        if (member.Kind is MemberKind.CopyCollection or MemberKind.NestedCollection)
        {
            return member with
            {
                Order = order,
                SourceShape = CollectionShape.IEnumerable,
                SourceTypeName = $"global::System.Collections.Generic.IEnumerable<{member.SourceItemName}>",
            };
        }

        var problem = member.Kind == MemberKind.Converter
            ? "[MapWith] converts the whole collection. Order the items in its method instead"
            : $"{request.ToLabel} isn't a collection Castaway fills item by item. Change its type, or remove the attribute";
        Report(request.From.ContainingType, request.From, problem, location, diagnostics);
        return member;
    }

    private static void Report(
        INamedTypeSymbol owner, IPropertySymbol property, string problem, LocationInfo? location, List<DiagnosticInfo> diagnostics) =>
        diagnostics.Add(DiagnosticInfo.Create(
            Diagnostics.OrderInvalid, MemberClassifier.LocationOf(property, location), $"{owner.Name}.{property.Name}", problem));

    private static string? Problem(IPropertySymbol property, string name, Compilation compilation)
    {
        if (TypeFacts.Shape(property.Type, out var item) == CollectionShape.None)
        {
            return $"{property.Name} isn't a collection. Put the attribute on one, or remove it";
        }

        if (TypeFacts.MayBeNull(item!))
        {
            return "its items can be null. Make them non-nullable, or order them in a [MapWith] method";
        }

        var type = TypeFacts.Display(item!);
        var by = item is INamedTypeSymbol named ? TypeFacts.Properties(named).Find(p => p.Name == name) : null;
        if (by is null || !TypeFacts.CanRead(by, compilation))
        {
            return $"{type} has no property named {name}. Fix the name, or remove the attribute";
        }

        return IsComparable(TypeFacts.Core(by.Type)) ? null : $"{type}.{name} is {TypeFacts.Display(by.Type)}, which has no order. Name another property";
    }

    private static bool IsComparable(ITypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Enum)
        {
            return true;
        }

        foreach (var face in type.AllInterfaces)
        {
            if (TypeFacts.IsNamed(face.OriginalDefinition, "System.IComparable") || TypeFacts.IsNamed(face.OriginalDefinition, "System.IComparable`1"))
            {
                return true;
            }
        }

        return false;
    }
}
