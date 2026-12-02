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
        if (request.Converter is not null)
        {
            return Converter(request, compilation, location, diagnostics);
        }

        var from = request.From.Type;
        var to = request.ToValueType;
        if (TypeFacts.LosesNull(from, to))
        {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NullableToNonNullable, location, request.FromLabel, request.ToLabel));
            return null;
        }

        var sourceShape = TypeFacts.Shape(from, out var sourceItem);
        var destinationShape = TypeFacts.Shape(to, out var destinationItem);
        if (sourceShape != CollectionShape.None && TypeFacts.IsWritable(destinationShape))
        {
            if (TypeFacts.LosesNull(sourceItem!, destinationItem!))
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.NullableToNonNullable, location, $"An item of {request.FromLabel}", $"an item of {request.ToLabel}"));
                return null;
            }

            var sameItems = SymbolEqualityComparer.Default.Equals(sourceItem, destinationItem);
            return Create(
                request,
                location,
                sameItems ? MemberKind.CopyCollection : MemberKind.NestedCollection,
                sourceShape: sourceShape,
                destinationShape: destinationShape,
                sourceItem: sourceItem,
                destinationItem: destinationItem);
        }

        var conversion = compilation.ClassifyConversion(from, to);
        return conversion.Exists && conversion.IsImplicit
            ? Create(request, location, MemberKind.Direct)
            : Create(request, location, MemberKind.Nested, sourceItem: from, destinationItem: to);
    }

    /// <summary>A constructor argument with no value, which an error has already reported.</summary>
    public static MemberMap Missing(IParameterSymbol parameter) => new(
        DestinationName: parameter.Name,
        SourceName: string.Empty,
        Kind: MemberKind.Missing,
        IsArgument: true,
        Converter: null,
        SourceShape: CollectionShape.None,
        DestinationShape: CollectionShape.None,
        SourceTypeName: null,
        SourceItemKey: null,
        SourceItemName: null,
        DestinationItemKey: null,
        DestinationItemName: null,
        CheckNull: false,
        CheckItemNull: false,
        Labels: new MemberLabels(string.Empty, string.Empty, string.Empty, string.Empty),
        Location: null);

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

        var candidates = converter.Type?.GetMembers(methodName) ?? ImmutableArray<ISymbol>.Empty;
        foreach (var member in candidates)
        {
            if (member is IMethodSymbol { IsStatic: true, IsGenericMethod: false, ReturnsVoid: false, Parameters.Length: 1 } method
                && compilation.IsSymbolAccessibleWithin(method, compilation.Assembly)
                && compilation.ClassifyConversion(request.From.Type, method.Parameters[0].Type).IsImplicit
                && compilation.ClassifyConversion(method.ReturnType, request.ToValueType).IsImplicit)
            {
                return Create(request, location, MemberKind.Converter, converter: TypeFacts.NonNullCodeName(converter.Type!) + "." + method.Name);
            }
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

    private static MemberMap Create(
        ConversionRequest request,
        LocationInfo? location,
        MemberKind kind,
        string? converter = null,
        CollectionShape sourceShape = CollectionShape.None,
        CollectionShape destinationShape = CollectionShape.None,
        ITypeSymbol? sourceItem = null,
        ITypeSymbol? destinationItem = null)
    {
        var from = request.From.Type;
        var to = request.ToValueType;
        var labels = new MemberLabels(request.FromLabel, TypeFacts.Display(from), request.ToLabel, TypeFacts.Display(to));
        return new MemberMap(
            DestinationName: request.To.Name,
            SourceName: request.From.Name,
            Kind: kind,
            IsArgument: request.IsArgument,
            Converter: converter,
            SourceShape: sourceShape,
            DestinationShape: destinationShape,
            SourceTypeName: TypeFacts.NonNullCodeName(from),
            SourceItemKey: sourceItem is null ? null : TypeFacts.Key(sourceItem),
            SourceItemName: sourceItem is null ? null : TypeFacts.CodeName(sourceItem),
            DestinationItemKey: destinationItem is null ? null : TypeFacts.Key(destinationItem),
            DestinationItemName: destinationItem is null ? null : TypeFacts.CodeName(destinationItem),
            CheckNull: TypeFacts.IsNullable(from) && TypeFacts.IsNullable(to),
            CheckItemNull: kind == MemberKind.NestedCollection && TypeFacts.IsNullable(sourceItem!) && TypeFacts.IsNullable(destinationItem!),
            Labels: labels,
            Location: location);
    }
}
