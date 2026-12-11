using System.Collections.Generic;
using System.Collections.Immutable;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>Decides how one destination property or constructor argument is filled, or reports why it can't be.</summary>
internal static class MemberClassifier
{
    public static MemberMap? Classify(ConversionRequest request, CSharpCompilation compilation, LocationInfo? fallback, List<DiagnosticInfo> diagnostics)
    {
        var location = LocationOf(request.To, fallback) ?? LocationOf(request.From, fallback);
        if (WholeConverter(request, compilation) is { } whole)
        {
            // It reads the object, not the value, so nothing on the way to the value needs checking.
            return Create(request, compilation, location, diagnostics, MemberKind.Converter, converter: whole) with { SourceName = string.Empty };
        }

        if (!NullGuards(request, location, diagnostics, out var guards))
        {
            return null;
        }

        var member = ClassifyValue(request, compilation, location, diagnostics);
        if (member is not null)
        {
            member = ItemOrderReader.Apply(member, request, compilation, location, diagnostics);
        }

        return member is null || guards.Count == 0
            ? member
            : member with
            {
                NullGuards = new EquatableArray<string>([.. guards]),
                GuardTypeName = request.ToValueType.IsValueType ? TypeFacts.CodeName(request.ToValueType) : null,
            };
    }

    /// <summary>
    /// The parts of a flattened path to check for null. A part that may be null is checked when the destination can
    /// hold null; when it can't, a part declared nullable (<c>Customer?</c>) is CAST004 and false is returned, and
    /// one without annotations is read as it is, like the rest of the code in that project.
    /// </summary>
    private static bool NullGuards(ConversionRequest request, LocationInfo? location, List<DiagnosticInfo> diagnostics, out List<string> guards)
    {
        guards = new List<string>();
        var path = string.Empty;
        foreach (var part in request.Through ?? [])
        {
            path = path.Length == 0 ? part.Name : path + "." + part.Name;
            if (!TypeFacts.IsNullable(part.Type))
            {
                continue;
            }

            if (TypeFacts.IsNullable(request.ToValueType))
            {
                guards.Add(path);
            }
            else if (part.Type.NullableAnnotation == NullableAnnotation.Annotated)
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.NullableToNonNullable, location, $"{request.FromType.Name}.{path}", request.ToLabel));
                return false;
            }
        }

        return true;
    }

    private static MemberMap? ClassifyValue(ConversionRequest request, CSharpCompilation compilation, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        if (request.Converter is not null)
        {
            return Converter(request, compilation, location, diagnostics);
        }

        var from = request.From.Type;
        var to = request.ToValueType;
        if (TypeFacts.LosesNull(from, to, compilation))
        {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NullableToNonNullable, location, request.FromLabel, request.ToLabel));
            return null;
        }

        var sourceShape = TypeFacts.Shape(from, out var sourceItem);
        var destinationShape = TypeFacts.Shape(to, out var destinationItem);
        if (sourceShape != CollectionShape.None && TypeFacts.IsWritable(destinationShape))
        {
            if (TypeFacts.LosesNull(sourceItem!, destinationItem!, compilation))
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.NullableToNonNullable, location, $"An item of {request.FromLabel}", $"an item of {request.ToLabel}"));
                return null;
            }

            var sameItems = SymbolEqualityComparer.Default.Equals(sourceItem, destinationItem);
            var itemLabels = ($"An item of {request.FromLabel}", $"an item of {request.ToLabel}");
            if (!sameItems && EnumClassifier.TryClassify(sourceItem!, destinationItem!, false, itemLabels, location, diagnostics, out var items))
            {
                return items is null ? null : Create(
                    request,
                    compilation,
                    location,
                    diagnostics,
                    MemberKind.EnumCollection,
                    enumConversion: items,
                    sourceShape: sourceShape,
                    destinationShape: destinationShape,
                    sourceItem: sourceItem,
                    destinationItem: destinationItem);
            }

            if (!sameItems && BuiltinClassifier.TryClassify(sourceItem!, destinationItem!, false, itemLabels, location, diagnostics, out var converted))
            {
                return converted is null ? null : Create(
                    request,
                    compilation,
                    location,
                    diagnostics,
                    MemberKind.BuiltinCollection,
                    builtin: converted,
                    sourceShape: sourceShape,
                    destinationShape: destinationShape,
                    sourceItem: sourceItem,
                    destinationItem: destinationItem);
            }

            return Create(
                request,
                compilation,
                location,
                diagnostics,
                sameItems ? MemberKind.CopyCollection : MemberKind.NestedCollection,
                sourceShape: sourceShape,
                destinationShape: destinationShape,
                sourceItem: sourceItem,
                destinationItem: destinationItem);
        }

        var conversion = compilation.ClassifyConversion(from, to);
        if (conversion.Exists && conversion.IsImplicit)
        {
            return Create(request, compilation, location, diagnostics, MemberKind.Direct);
        }

        var labels = (request.FromLabel, request.ToLabel);
        if (EnumClassifier.TryClassify(from, to, true, labels, location, diagnostics, out var value))
        {
            return value is null ? null : Create(request, compilation, location, diagnostics, MemberKind.Enum, enumConversion: value);
        }

        return BuiltinClassifier.TryClassify(from, to, true, labels, location, diagnostics, out var builtin)
            ? builtin is null ? null : Create(request, compilation, location, diagnostics, MemberKind.Builtin, builtin: builtin)
            : Create(request, compilation, location, diagnostics, MemberKind.Nested, sourceItem: from, destinationItem: to);
    }

    /// <summary>A constructor argument with no value, which an error has already reported.</summary>
    public static MemberMap Missing(IParameterSymbol parameter) =>
        MemberMap.Of(parameter.Name, MemberKind.Missing) with { IsArgument = true };

    /// <summary>The property's own location in source, or <paramref name="fallback"/> when it's in metadata.</summary>
    public static LocationInfo? LocationOf(ISymbol symbol, LocationInfo? fallback)
    {
        foreach (var location in symbol.Locations)
        {
            if (location.IsInSource)
            {
                return LocationInfo.From(location);
            }
        }

        return fallback;
    }

    /// <summary>The converter's method when it takes the whole object, because it has none that takes the value; null otherwise.</summary>
    private static string? WholeConverter(ConversionRequest request, CSharpCompilation compilation) =>
        request is { Converter: { } converter, ConverterMethod: { } name }
        && ConverterMethod(converter, name, request.From.Type, request.ToValueType, compilation) is null
            ? ConverterMethod(converter, name, request.FromType, request.ToValueType, compilation)
            : null;

    private static MemberMap? Converter(ConversionRequest request, CSharpCompilation compilation, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        var converter = request.Converter!;
        var methodName = request.ConverterMethod;
        if (methodName is null)
        {
            diagnostics.Add(DiagnosticInfo.Create(
                Diagnostics.ConverterMissingFrom, location, converter.OwnerLabel, request.FromType.Name, request.ToType.Name));
            return null;
        }

        if (ConverterMethod(converter, methodName, request.From.Type, request.ToValueType, compilation) is { } method)
        {
            return Create(request, compilation, location, diagnostics, MemberKind.Converter, converter: method);
        }

        diagnostics.Add(DiagnosticInfo.Create(
            Diagnostics.ConverterInvalid,
            location,
            converter.OwnerLabel,
            converter.Type?.Name ?? "?",
            methodName,
            TypeFacts.Display(request.From.Type),
            TypeFacts.Display(request.ToValueType)));
        return null;
    }

    /// <summary>
    /// The static method of the converter that takes <paramref name="from"/> and returns <paramref name="to"/>, as
    /// written in code, or null when there's none.
    /// </summary>
    public static string? ConverterMethod(
        ConverterAttribute converter, string name, ITypeSymbol from, ITypeSymbol to, CSharpCompilation compilation)
    {
        foreach (var member in converter.Type?.GetMembers(name) ?? ImmutableArray<ISymbol>.Empty)
        {
            if (member is IMethodSymbol { IsStatic: true, IsGenericMethod: false, ReturnsVoid: false, Parameters.Length: 1 } method
                && compilation.IsSymbolAccessibleWithin(method, compilation.Assembly)
                && compilation.ClassifyConversion(from, method.Parameters[0].Type).IsImplicit
                && compilation.ClassifyConversion(method.ReturnType, to).IsImplicit)
            {
                return TypeFacts.NonNullCodeName(converter.Type!) + "." + method.Name;
            }
        }

        return null;
    }

    private static MemberMap Create(
        ConversionRequest request,
        CSharpCompilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        MemberKind kind,
        string? converter = null,
        EnumConversion? enumConversion = null,
        BuiltinConversion? builtin = null,
        CollectionShape sourceShape = CollectionShape.None,
        CollectionShape destinationShape = CollectionShape.None,
        ITypeSymbol? sourceItem = null,
        ITypeSymbol? destinationItem = null)
    {
        var from = request.From.Type;
        var to = request.ToValueType;
        var labels = new MemberLabels(request.FromLabel, TypeFacts.Display(from), request.ToLabel, TypeFacts.Display(to));
        var member = new MemberMap(
            DestinationName: request.To.Name,
            SourceName: request.SourcePath,
            Kind: kind,
            IsArgument: request.IsArgument,
            CanUpdate: CanUpdate(request, compilation),
            Converter: converter,
            Enum: enumConversion,
            Builtin: builtin,
            SourceShape: sourceShape,
            DestinationShape: destinationShape,
            SourceTypeName: TypeFacts.NonNullCodeName(from),
            SourceItemKey: sourceItem is null ? null : TypeFacts.Key(sourceItem),
            SourceItemName: sourceItem is null ? null : TypeFacts.CodeName(sourceItem),
            DestinationItemKey: destinationItem is null ? null : TypeFacts.Key(destinationItem),
            DestinationItemName: destinationItem is null ? null : TypeFacts.CodeName(destinationItem),
            CheckNull: TypeFacts.IsNullable(from) && TypeFacts.IsNullable(to),
            CheckItemNull: kind == MemberKind.NestedCollection && TypeFacts.IsNullable(sourceItem!) && TypeFacts.IsNullable(destinationItem!),
            NullGuards: EquatableArray<string>.Empty,
            GuardTypeName: null,
            Parts: EquatableArray<MemberMap>.Empty,
            Labels: labels,
            Location: location)
        {
            IsRequired = request.To is IPropertySymbol { IsRequired: true },
        };
        return kind is MemberKind.Nested or MemberKind.NestedCollection
            ? ParentKeyReader.Apply(member, request, destinationItem!, compilation, location, diagnostics)
            : member;
    }

    /// <summary>
    /// True when an existing object's property can take the value: a class's property with an accessible <c>set</c>
    /// (not <c>init</c>), whose type is the type the value converts to. A constructor parameter can have a different
    /// type from its property, and then the property isn't set.
    /// </summary>
    private static bool CanUpdate(ConversionRequest request, CSharpCompilation compilation) =>
        request.To is IPropertySymbol property
        && TypeFacts.CanUpdate(request.ToType, property, compilation)
        && SymbolEqualityComparer.IncludeNullability.Equals(property.Type, request.ToValueType);
}
