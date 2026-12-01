using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>A <c>[MapWith]</c> and the property label it sits on, e.g. <c>RecipeEntity.Tags</c>.</summary>
internal sealed record ConverterAttribute(INamedTypeSymbol? Type, string? ToMethod, string? FromMethod, string OwnerLabel)
{
    public static ConverterAttribute? Read(INamedTypeSymbol owner, IPropertySymbol property)
    {
        var attribute = AttributeReader.Find(property, KnownNames.MapWith);
        return attribute is null
            ? null
            : new ConverterAttribute(
                AttributeReader.Argument(attribute, 0) as INamedTypeSymbol,
                AttributeReader.Argument(attribute, 1) as string,
                AttributeReader.Argument(attribute, 2) as string,
                $"{owner.Name}.{property.Name}");
    }
}
