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

        var rules = PairRules.Read(source, target, attribute, location, diagnostics);
        CheckOrders(source, compilation, location, diagnostics);
        CheckOrders(target, compilation, location, diagnostics);
        var links = PropertyLinker.Link(source, target, rules, compilation, location, diagnostics, out var flats, out var computed, out var dropped);
        for (var i = 0; i < links.Count; i++)
        {
            links[i] = links[i] with { Converter = Converter(source, target, links[i], compilation, location, diagnostics) };
        }

        var toValues = FixedValues.Build(target, toConstructor, emitTo, rules, compilation, location, diagnostics);
        var fromValues = FixedValues.Build(source, fromConstructor, emitFrom, rules, compilation, location, diagnostics);
        var toInputs = EquatableArray<MethodInput>.Empty;
        var fromInputs = EquatableArray<MethodInput>.Empty;
        if (emitTo)
        {
            toValues.AddRange(ComputedValues.Build(source, target, computed, rules, true, compilation, location, diagnostics));
            toValues.AddRange(InputValues.Build(target, toConstructor, rules, compilation, location, diagnostics, out toInputs));
        }

        if (emitFrom)
        {
            fromValues.AddRange(ComputedValues.Build(target, source, computed, rules, false, compilation, location, diagnostics));
            fromValues.AddRange(InputValues.Build(source, fromConstructor, rules, compilation, location, diagnostics, out fromInputs));
        }

        var toMembers = emitTo ? Members(source, target, toConstructor, links, flats, toValues, rules, true, compilation, location, diagnostics) : [];
        var fromMembers = emitFrom ? Members(target, source, fromConstructor, links, flats, fromValues, rules, false, compilation, location, diagnostics) : [];

        if (emitTo)
        {
            RequiredProperties.Check(target, toConstructor, toMembers, links, dropped, rules, true, location, diagnostics);
        }

        if (emitFrom)
        {
            RequiredProperties.Check(source, fromConstructor, fromMembers, links, dropped, rules, false, location, diagnostics);
        }

        // An input's type is part of the method's signature, so it limits the access as the mapped types do.
        var typesArePublic = TypeFacts.IsPublic(source) && TypeFacts.IsPublic(target);
        if (typesArePublic && (InputValues.HiddenType(toValues) ?? InputValues.HiddenType(fromValues)) is { } hidden)
        {
            typesArePublic = false;
            if (MapsToReader.Access(attribute) == MethodAccess.Public)
            {
                diagnostics.Add(DiagnosticInfo.Create(Diagnostics.CannotBePublic, location, source.Name, target.Name, TypeFacts.Display(hidden)));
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
            ToInputs: toInputs,
            FromInputs: fromInputs,
            ToKey: emitTo ? KeyFinder.Find(target, toMembers, compilation) : null,
            FromKey: emitFrom ? KeyFinder.Find(source, fromMembers, compilation) : null,
            Access: MapsToReader.Access(attribute),
            TypesArePublic: typesArePublic,
            AreClasses: source.IsReferenceType && target.IsReferenceType,
            PreserveReferences: AttributeReader.Named(attribute, "PreserveReferences") is true,
            Location: location);
    }

    /// <summary>Reports every <c>[MapOrderBy]</c> that can't work, including on a type this mapping only writes.</summary>
    private static void CheckOrders(INamedTypeSymbol type, Compilation compilation, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        foreach (var property in TypeFacts.Properties(type))
        {
            ItemOrderReader.Read(property.ContainingType, property, compilation, location, diagnostics);
        }
    }

    /// <summary>
    /// The members of one method: the constructor's arguments first, in order, then the properties the initializer
    /// sets, linked ones, then flattened ones, then the objects unflattening rebuilds and the
    /// <paramref name="values"/> known already: fixed, computed and given ones. A property the constructor fills
    /// isn't set again.
    /// </summary>
    private static List<MemberMap> Members(
        INamedTypeSymbol fromType,
        INamedTypeSymbol toType,
        IMethodSymbol? constructor,
        List<PropertyLink> links,
        List<FlatLink> flats,
        List<(IPropertySymbol Property, MemberMap Member)> values,
        PairRules rules,
        bool forward,
        CSharpCompilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var members = new List<MemberMap>();
        var filled = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
        var made = Unflattener.Build(fromType, toType, constructor, flats.FindAll(f => !rules.Skips(f, forward)), forward, compilation, location, diagnostics);
        made.AddRange(values);
        var arguments = ArgumentMatcher.Match(
            constructor, fromType, toType, links, flats, made, rules, forward, compilation, location, diagnostics, filled, out var madeArguments);
        for (var i = 0; i < arguments.Count; i++)
        {
            var argument = arguments[i] is { } request ? MemberClassifier.Classify(request, compilation, location, diagnostics) : madeArguments[i];
            members.Add(argument ?? MemberClassifier.Missing(constructor!.Parameters[i]));
        }

        foreach (var link in links)
        {
            var from = link.From(forward);
            var to = link.To(forward);
            if (!filled.Contains(to) && !rules.Skips(link, forward) && TypeFacts.CanRead(from, compilation) && TypeFacts.CanWrite(to, compilation))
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
            if (flat.Forward == forward && !rules.Skips(flat, forward) && !filled.Contains(flat.To) && TypeFacts.CanWrite(flat.To, compilation))
            {
                var request = flat.Request(fromType, toType, flat.To, flat.To.Type, isArgument: false, compilation);
                if (MemberClassifier.Classify(request, compilation, location, diagnostics) is { } member)
                {
                    members.Add(member);
                }
            }
        }

        foreach (var (property, member) in made)
        {
            if (!filled.Contains(property) && TypeFacts.CanWrite(property, compilation))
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
        Compilation compilation,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var onSource = ConverterAttribute.Read(source, link.Source, compilation);
        var onTarget = ConverterAttribute.Read(target, link.Target, compilation);
        if (onSource is not null && onTarget is not null)
        {
            diagnostics.Add(DiagnosticInfo.Create(
                Diagnostics.ConverterOnBothSides, MemberClassifier.LocationOf(link.Target, location), onSource.OwnerLabel, onTarget.OwnerLabel));
        }

        return onSource ?? onTarget;
    }
}
