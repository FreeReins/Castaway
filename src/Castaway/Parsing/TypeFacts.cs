using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>Questions about types and properties, answered from symbols.</summary>
internal static class TypeFacts
{
    /// <summary>Fully qualified, with <c>?</c> on nullable reference types: for writing code.</summary>
    public static readonly SymbolDisplayFormat CodeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>The name to write in code, including nullable annotations.</summary>
    public static string CodeName(ITypeSymbol type) => type.ToDisplayString(CodeFormat);

    /// <summary>The name to write in code for a value already checked not to be null.</summary>
    public static string NonNullCodeName(ITypeSymbol type) =>
        CodeName(type.IsReferenceType ? type.WithNullableAnnotation(NullableAnnotation.NotAnnotated) : type);

    /// <summary>The name that identifies a type regardless of nullable annotations: for looking up mappings.</summary>
    public static string Key(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    /// <summary>The short name people read in messages.</summary>
    public static string Display(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    /// <summary>
    /// True when a value of this type may be null: an annotated or unannotated (oblivious) reference type, or
    /// <c>Nullable&lt;T&gt;</c>.
    /// </summary>
    public static bool IsNullable(ITypeSymbol type) =>
        type.IsReferenceType
            ? type.NullableAnnotation != NullableAnnotation.NotAnnotated
            : type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

    /// <summary>
    /// True when <paramref name="source"/> may be null but <paramref name="destination"/> may not: a reference type
    /// declared nullable going to one that isn't, or a <c>Nullable&lt;T&gt;</c> going to a value type its
    /// <c>T</c> converts to implicitly (<c>int?</c> to <c>int</c> or <c>long</c>).
    /// </summary>
    public static bool LosesNull(ITypeSymbol source, ITypeSymbol destination, CSharpCompilation compilation)
    {
        if (destination.IsReferenceType)
        {
            return destination.NullableAnnotation == NullableAnnotation.NotAnnotated
                && source.IsReferenceType
                && source.NullableAnnotation == NullableAnnotation.Annotated;
        }

        var core = Core(source);
        return !ReferenceEquals(core, source)
            && !IsNullable(destination)
            && compilation.ClassifyConversion(core, destination).IsImplicit;
    }

    /// <summary>The type, or <c>T</c> for a <c>Nullable&lt;T&gt;</c>.</summary>
    public static ITypeSymbol Core(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } named ? named.TypeArguments[0] : type;

    /// <summary>
    /// A <c>Nullable&lt;T&gt;</c>, or a reference type declared nullable (<c>string?</c>). Unlike
    /// <see cref="IsNullable"/>, a reference type without annotations isn't counted: it's read as it is.
    /// </summary>
    public static bool MayBeNull(ITypeSymbol type) =>
        type.IsReferenceType ? type.NullableAnnotation == NullableAnnotation.Annotated : !ReferenceEquals(Core(type), type);

    public static CollectionShape Shape(ITypeSymbol type, out ITypeSymbol? item)
    {
        item = null;
        if (type is IArrayTypeSymbol { Rank: 1 } array)
        {
            item = array.ElementType;
            return CollectionShape.Array;
        }

        if (type.SpecialType == SpecialType.System_String || type is not INamedTypeSymbol named)
        {
            return CollectionShape.None;
        }

        if (named.IsGenericType && named.TypeArguments.Length == 1)
        {
            var shape = KnownShape(named.OriginalDefinition);
            if (shape != CollectionShape.None)
            {
                item = named.TypeArguments[0];
                return shape;
            }
        }

        foreach (var face in named.AllInterfaces)
        {
            if (face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
            {
                item = face.TypeArguments[0];
                return CollectionShape.OtherEnumerable;
            }
        }

        return CollectionShape.None;
    }

    /// <summary>True for the collection types the generator can write.</summary>
    public static bool IsWritable(CollectionShape shape) =>
        shape is not CollectionShape.None and not CollectionShape.OtherEnumerable;

    /// <summary>Destinations that get a <c>T[]</c>: cheapest to build, and read-only through these types anyway.</summary>
    public static bool BuildsArray(CollectionShape shape) =>
        shape is CollectionShape.Array or CollectionShape.IEnumerable
            or CollectionShape.IReadOnlyList or CollectionShape.IReadOnlyCollection;

    /// <summary>Destinations that get a <c>HashSet&lt;T&gt;</c>.</summary>
    public static bool BuildsSet(CollectionShape shape) => shape is CollectionShape.HashSet or CollectionShape.ISet;

    /// <summary>
    /// False for private or protected types. <paramref name="isPublic"/> is true when the type and every type
    /// containing it are public.
    /// </summary>
    public static bool IsAccessible(INamedTypeSymbol type, out bool isPublic)
    {
        isPublic = true;
        for (var current = type; current is not null; current = current.ContainingType)
        {
            switch (current.DeclaredAccessibility)
            {
                case Accessibility.Public:
                    break;
                case Accessibility.Internal:
                case Accessibility.ProtectedOrInternal:
                    isPublic = false;
                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    /// <summary>True when the type and every type containing it are public.</summary>
    public static bool IsPublic(INamedTypeSymbol type) => IsAccessible(type, out var isPublic) && isPublic;

    /// <summary>True when the type, its items and its type arguments are all public, so a public method can take it.</summary>
    public static bool IsPublicThroughout(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => IsPublicThroughout(array.ElementType),
        INamedTypeSymbol named => IsPublic(named) && named.TypeArguments.All(IsPublicThroughout),
        _ => true,
    };

    public static bool IsGeneric(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.IsGenericType)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The constructors the generated code could call to create the type. Null when it can't be created: it's
    /// abstract or static, or has no accessible constructor. Empty when it needs no arguments: a struct, or a class
    /// with an accessible parameterless constructor. Otherwise the accessible constructors with the most parameters,
    /// leaving out a record's copy constructor; more than one means the choice is ambiguous.
    /// </summary>
    public static List<IMethodSymbol>? Constructors(INamedTypeSymbol type, Compilation compilation)
    {
        if (type.IsAbstract || type.IsStatic || type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
        {
            return null;
        }

        var result = new List<IMethodSymbol>();
        if (type.TypeKind == TypeKind.Struct)
        {
            return result;
        }

        foreach (var constructor in type.InstanceConstructors)
        {
            if (!compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly) || IsCopyConstructor(type, constructor))
            {
                continue;
            }

            if (constructor.Parameters.Length == 0)
            {
                result.Clear();
                return result;
            }

            if (result.Count > 0 && constructor.Parameters.Length > result[0].Parameters.Length)
            {
                result.Clear();
            }

            if (result.Count == 0 || constructor.Parameters.Length == result[0].Parameters.Length)
            {
                result.Add(constructor);
            }
        }

        return result.Count == 0 ? null : result;
    }

    /// <summary>The instance properties of the type and its base types; the most derived one wins a name.</summary>
    public static List<IPropertySymbol> Properties(INamedTypeSymbol type)
    {
        var seen = new HashSet<string>();
        var result = new List<IPropertySymbol>();
        for (INamedTypeSymbol? current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol { IsStatic: false, IsIndexer: false, CanBeReferencedByName: true } property
                    && seen.Add(property.Name))
                {
                    result.Add(property);
                }
            }
        }

        return result;
    }

    public static bool CanRead(IPropertySymbol property, Compilation compilation) =>
        property.GetMethod is { } getter && compilation.IsSymbolAccessibleWithin(getter, compilation.Assembly);

    public static bool CanWrite(IPropertySymbol property, Compilation compilation) =>
        property.SetMethod is { } setter && compilation.IsSymbolAccessibleWithin(setter, compilation.Assembly);

    /// <summary>
    /// True when <paramref name="property"/> can be set on an object that already exists: one of a class, with an
    /// accessible <c>set</c>, not <c>init</c>.
    /// </summary>
    public static bool CanUpdate(INamedTypeSymbol owner, IPropertySymbol property, Compilation compilation) =>
        owner.IsReferenceType && property.SetMethod is { IsInitOnly: false } && CanWrite(property, compilation);

    private static CollectionShape KnownShape(INamedTypeSymbol definition) => definition.SpecialType switch
    {
        SpecialType.System_Collections_Generic_IEnumerable_T => CollectionShape.IEnumerable,
        SpecialType.System_Collections_Generic_IList_T => CollectionShape.IList,
        SpecialType.System_Collections_Generic_ICollection_T => CollectionShape.ICollection,
        SpecialType.System_Collections_Generic_IReadOnlyList_T => CollectionShape.IReadOnlyList,
        SpecialType.System_Collections_Generic_IReadOnlyCollection_T => CollectionShape.IReadOnlyCollection,
        _ when IsNamed(definition, "System.Collections.Generic.List`1") => CollectionShape.List,
        _ when IsNamed(definition, "System.Collections.Generic.HashSet`1") => CollectionShape.HashSet,
        _ when IsNamed(definition, "System.Collections.Generic.ISet`1") => CollectionShape.ISet,
        _ => CollectionShape.None,
    };

    /// <summary>
    /// True when <paramref name="type"/> is the top-level type with the full metadata name <paramref name="fullName"/>
    /// (for example <c>System.Collections.Generic.List`1</c>). Compares name parts in place, so it allocates nothing.
    /// </summary>
    public static bool IsNamed(INamedTypeSymbol? type, string fullName)
    {
        if (type is null || type.ContainingType is not null)
        {
            return false;
        }

        var start = fullName.LastIndexOf('.') + 1;
        if (!NameMatches(type.MetadataName, fullName, start, fullName.Length))
        {
            return false;
        }

        var ns = type.ContainingNamespace;
        for (var end = start - 1; end > 0; end = start - 1)
        {
            start = fullName.LastIndexOf('.', end - 1) + 1;
            if (ns is null || ns.IsGlobalNamespace || !NameMatches(ns.Name, fullName, start, end))
            {
                return false;
            }

            ns = ns.ContainingNamespace;
        }

        return ns is null || ns.IsGlobalNamespace;
    }

    /// <summary>The property with this name, or else one whose name differs only in case (a parameter's name).</summary>
    public static IPropertySymbol? Named(List<IPropertySymbol> properties, string name) =>
        properties.Find(p => p.Name == name) ?? properties.Find(p => string.Equals(p.Name, name, System.StringComparison.OrdinalIgnoreCase));

    private static bool IsCopyConstructor(INamedTypeSymbol type, IMethodSymbol constructor) =>
        constructor.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type.OriginalDefinition, type.OriginalDefinition);

    private static bool NameMatches(string name, string text, int start, int end) =>
        name.Length == end - start && string.CompareOrdinal(name, 0, text, start, name.Length) == 0;
}
