namespace Castaway.Model;

/// <summary>Everything needed to write one <c>&lt;Source&gt;Mapping</c> class. Holds no symbols or syntax.</summary>
/// <param name="Namespace">
/// The namespace of the class: the one named on <c>[MapsTo]</c> or else the source type's, or null for the global one.
/// </param>
/// <param name="ClassName">The generated class.</param>
/// <param name="HintName">The generated file. Unique per type, even when class names clash.</param>
/// <param name="TypesArePublic">True when every type mapped is public, so the class is too unless a setting says otherwise.</param>
/// <param name="SourceShortName">The type's own name, for the class's summary.</param>
/// <param name="TypeName">The type's name with its containing types, for messages.</param>
/// <param name="Pairs">One per <c>[MapsTo]</c>.</param>
/// <param name="Diagnostics">Problems found while reading the type.</param>
/// <param name="Location">The type's name in source.</param>
internal sealed record MappingModel(
    string? Namespace,
    string ClassName,
    string HintName,
    bool TypesArePublic,
    string SourceShortName,
    string TypeName,
    EquatableArray<PairModel> Pairs,
    EquatableArray<DiagnosticInfo> Diagnostics,
    LocationInfo? Location)
{
    public string QualifiedClassName => "global::" + (Namespace is null ? string.Empty : Namespace + ".") + ClassName;

    public GeneratedName GeneratedName => new(QualifiedClassName, HintName, TypeName);

    /// <summary>
    /// The model without locations or diagnostics. Locations move whenever a line is added above the type, and the
    /// generated code doesn't depend on them, so leaving them out keeps the file cached.
    /// </summary>
    public MappingModel ForEmit()
    {
        var pairs = new PairModel[Pairs.Count];
        for (var i = 0; i < pairs.Length; i++)
        {
            var pair = Pairs[i];
            pairs[i] = pair with { Location = null, ToMembers = WithoutLocations(pair.ToMembers), FromMembers = WithoutLocations(pair.FromMembers) };
        }

        return this with { Pairs = new EquatableArray<PairModel>(pairs), Diagnostics = EquatableArray<DiagnosticInfo>.Empty, Location = null };
    }

    private static EquatableArray<MemberMap> WithoutLocations(EquatableArray<MemberMap> members)
    {
        var result = new MemberMap[members.Count];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = members[i] with { Location = null, Parts = WithoutLocations(members[i].Parts) };
        }

        return new EquatableArray<MemberMap>(result);
    }
}
