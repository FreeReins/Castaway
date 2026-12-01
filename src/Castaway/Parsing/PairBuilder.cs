using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>Turns one <c>[MapsTo]</c> into a <see cref="PairModel"/>: links properties, then classifies each link.</summary>
internal static class PairBuilder
{
    public static PairModel Build(
        INamedTypeSymbol source,
        INamedTypeSymbol target,
        AttributeData attribute,
        CSharpCompilation compilation,
        List<DiagnosticInfo> diagnostics)
    {
        var location = LocationInfo.From(attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation());
        var direction = AttributeReader.Named(attribute, "Direction") as int? ?? 0;
        var emitTo = direction != 2 && CheckCreatable(target, compilation, location, diagnostics);
        var emitFrom = direction != 1 && CheckCreatable(source, compilation, location, diagnostics);

        var toMembers = new List<MemberMap>();
        var fromMembers = new List<MemberMap>();
        foreach (var link in PropertyLinker.Link(source, target, compilation, location, diagnostics))
        {
            var converter = Converter(source, target, link, location, diagnostics);
            if (emitTo && TypeFacts.CanRead(link.Source, compilation) && TypeFacts.CanWrite(link.Target, compilation))
            {
                var request = new ConversionRequest(source, link.Source, target, link.Target, converter, converter?.ToMethod);
                Add(toMembers, MemberClassifier.Classify(request, compilation, location, diagnostics));
            }

            if (emitFrom && TypeFacts.CanRead(link.Target, compilation) && TypeFacts.CanWrite(link.Source, compilation))
            {
                var request = new ConversionRequest(target, link.Target, source, link.Source, converter, converter?.FromMethod);
                Add(fromMembers, MemberClassifier.Classify(request, compilation, location, diagnostics));
            }
        }

        return new PairModel(
            SourceName: TypeFacts.NonNullCodeName(source),
            TargetName: TypeFacts.NonNullCodeName(target),
            SourceKey: TypeFacts.Key(source),
            TargetKey: TypeFacts.Key(target),
            SourceShortName: source.Name,
            TargetShortName: target.Name,
            EmitTo: emitTo,
            EmitFrom: emitFrom,
            ToMethod: AttributeReader.Named(attribute, "ToMethod") as string,
            FromMethod: AttributeReader.Named(attribute, "FromMethod") as string,
            ToMembers: new EquatableArray<MemberMap>([.. toMembers]),
            FromMembers: new EquatableArray<MemberMap>([.. fromMembers]),
            Location: location);
    }

    private static bool CheckCreatable(INamedTypeSymbol type, Compilation compilation, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        if (TypeFacts.IsCreatable(type, compilation))
        {
            return true;
        }

        diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NotCreatable, location, type.Name));
        return false;
    }

    /// <summary>The <c>[MapWith]</c> on either property of the link. Having one on both is CAST011.</summary>
    private static ConverterAttribute? Converter(
        INamedTypeSymbol source,
        INamedTypeSymbol target,
        PropertyLink link,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var onSource = ConverterAttribute.Read(source, link.Source);
        var onTarget = ConverterAttribute.Read(target, link.Target);
        if (onSource is not null && onTarget is not null)
        {
            diagnostics.Add(DiagnosticInfo.Create(
                Diagnostics.ConverterOnBothSides, MemberClassifier.LocationOf(link.Target, location), onSource.OwnerLabel, onTarget.OwnerLabel));
        }

        return onSource ?? onTarget;
    }

    private static void Add(List<MemberMap> members, MemberMap? member)
    {
        if (member is not null)
        {
            members.Add(member);
        }
    }
}
