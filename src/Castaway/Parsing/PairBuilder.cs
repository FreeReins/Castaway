using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>
/// Turns one <c>[MapsTo]</c> into a <see cref="PairModel"/>: links properties, chooses the constructor each way,
/// then classifies its arguments and the properties left for the initializer.
/// </summary>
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
        IMethodSymbol? toConstructor = null;
        IMethodSymbol? fromConstructor = null;
        var emitTo = direction != 2 && CheckCreatable(target, compilation, location, diagnostics, out toConstructor);
        var emitFrom = direction != 1 && CheckCreatable(source, compilation, location, diagnostics, out fromConstructor);

        var links = PropertyLinker.Link(source, target, compilation, location, diagnostics, out var flats);
        for (var i = 0; i < links.Count; i++)
        {
            links[i] = links[i] with { Converter = Converter(source, target, links[i], location, diagnostics) };
        }

        var toMembers = emitTo ? Members(source, target, toConstructor, links, flats, true, compilation, location, diagnostics) : [];
        var fromMembers = emitFrom ? Members(target, source, fromConstructor, links, flats, false, compilation, location, diagnostics) : [];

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
            ToKey: emitTo ? KeyFinder.Find(target, toMembers, compilation) : null,
            FromKey: emitFrom ? KeyFinder.Find(source, fromMembers, compilation) : null,
            Location: location);
    }

    /// <summary>
    /// The members of one method: the constructor's arguments first, in order, then the properties the initializer
    /// sets, linked ones, then flattened ones, then the objects unflattening rebuilds. A property the constructor fills
    /// isn't set again.
    /// </summary>
    private static List<MemberMap> Members(
        INamedTypeSymbol fromType,
        INamedTypeSymbol toType,
        IMethodSymbol? constructor,
        List<PropertyLink> links,
        List<FlatLink> flats,
        bool forward,
        CSharpCompilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var members = new List<MemberMap>();
        var filled = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
        var rebuilt = Unflattener.Build(fromType, toType, constructor, flats, forward, compilation, location, diagnostics);
        var arguments = ArgumentMatcher.Match(
            constructor, fromType, toType, links, flats, rebuilt, forward, compilation, location, diagnostics, filled, out var rebuiltArguments);
        for (var i = 0; i < arguments.Count; i++)
        {
            var argument = arguments[i] is { } request ? MemberClassifier.Classify(request, compilation, location, diagnostics) : rebuiltArguments[i];
            members.Add(argument ?? MemberClassifier.Missing(constructor!.Parameters[i]));
        }

        foreach (var link in links)
        {
            var from = link.From(forward);
            var to = link.To(forward);
            if (!filled.Contains(to) && TypeFacts.CanRead(from, compilation) && TypeFacts.CanWrite(to, compilation))
            {
                var request = new ConversionRequest(fromType, from, toType, to, to.Type, link.Converter, link.ConverterMethod(forward), IsArgument: false);
                if (MemberClassifier.Classify(request, compilation, location, diagnostics) is { } member)
                {
                    members.Add(member);
                }
            }
        }

        foreach (var flat in flats)
        {
            if (flat.Forward == forward && !filled.Contains(flat.To) && TypeFacts.CanWrite(flat.To, compilation))
            {
                var request = flat.Request(fromType, toType, flat.To, flat.To.Type, isArgument: false);
                if (MemberClassifier.Classify(request, compilation, location, diagnostics) is { } member)
                {
                    members.Add(member);
                }
            }
        }

        foreach (var (root, member) in rebuilt)
        {
            if (!filled.Contains(root) && TypeFacts.CanWrite(root, compilation))
            {
                members.Add(member);
            }
        }

        return members;
    }

    /// <summary>
    /// True when the generated code can create <paramref name="type"/>. <paramref name="constructor"/> is the one it
    /// calls with arguments, or null when an object initializer is enough.
    /// </summary>
    private static bool CheckCreatable(
        INamedTypeSymbol type,
        Compilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        out IMethodSymbol? constructor)
    {
        constructor = null;
        var found = TypeFacts.Constructors(type, compilation);
        if (found is null)
        {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NotCreatable, location, type.Name));
            return false;
        }

        if (found.Count > 1)
        {
            diagnostics.Add(DiagnosticInfo.Create(
                Diagnostics.AmbiguousConstructor, location, type.Name, found.Count.ToString(), found[0].Parameters.Length.ToString()));
            return false;
        }

        constructor = found.Count == 1 ? found[0] : null;
        return true;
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
}
