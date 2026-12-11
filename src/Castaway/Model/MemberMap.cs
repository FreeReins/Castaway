namespace Castaway.Model;

/// <summary>One destination property or constructor argument, and how to fill it.</summary>
/// <param name="DestinationName">The property written, or the constructor parameter.</param>
/// <param name="SourceName">
/// The property read, or the dotted path of a flattened value (<c>Customer.Name</c>). Empty for a converter that takes
/// the whole source.
/// </param>
/// <param name="Kind">How the value is converted.</param>
/// <param name="IsArgument">True when the value is passed to the constructor rather than set in the initializer.</param>
/// <param name="CanUpdate">
/// True when the value can also be set on an existing object: the destination is a property of a class, with a
/// <c>set</c> accessor (not <c>init</c>), of the type the value converts to.
/// </param>
/// <param name="Converter">For <see cref="MemberKind.Converter"/>: the qualified static method.</param>
/// <param name="Enum">For <see cref="MemberKind.Enum"/> and <see cref="MemberKind.EnumCollection"/>: how a value converts.</param>
/// <param name="Builtin">For <see cref="MemberKind.Builtin"/> and <see cref="MemberKind.BuiltinCollection"/>: how a value converts.</param>
/// <param name="SourceShape">For collections: the kind of collection read.</param>
/// <param name="DestinationShape">For collections: the kind of collection written.</param>
/// <param name="SourceTypeName">For nested collections: the source collection type, as written in code.</param>
/// <param name="SourceItemKey">For nested kinds: the source item type, to look up the mapping method.</param>
/// <param name="SourceItemName">For collections: the source item type, as written in code.</param>
/// <param name="DestinationItemKey">For nested kinds: the destination item type, to look up the mapping method.</param>
/// <param name="DestinationItemName">
/// For collections: the destination item type, as written in code. For <see cref="MemberKind.Unflattened"/>: the type created.
/// </param>
/// <param name="CheckNull">True when the source value may be null and null is passed on.</param>
/// <param name="CheckItemNull">True when collection items may be null and null is passed on.</param>
/// <param name="NullGuards">
/// For a flattened value, the parts of <paramref name="SourceName"/> that may be null and are checked, such as
/// <c>Customer</c> in <c>Customer.Name</c>. When one is null, the destination gets null.
/// </param>
/// <param name="GuardTypeName">With null guards on a value type, the destination type as written in code, for <c>default(T)</c>.</param>
/// <param name="Parts">For <see cref="MemberKind.Unflattened"/>: the properties of the object created, read from the same source.</param>
/// <param name="Labels">Names for messages.</param>
/// <param name="Location">Where to report a problem with this member.</param>
internal sealed record MemberMap(
    string DestinationName,
    string SourceName,
    MemberKind Kind,
    bool IsArgument,
    bool CanUpdate,
    string? Converter,
    EnumConversion? Enum,
    BuiltinConversion? Builtin,
    CollectionShape SourceShape,
    CollectionShape DestinationShape,
    string? SourceTypeName,
    string? SourceItemKey,
    string? SourceItemName,
    string? DestinationItemKey,
    string? DestinationItemName,
    bool CheckNull,
    bool CheckItemNull,
    EquatableArray<string> NullGuards,
    string? GuardTypeName,
    EquatableArray<MemberMap> Parts,
    MemberLabels Labels,
    LocationInfo? Location)
{
    /// <summary>For <see cref="MemberKind.Constant"/>: the value, as written in code. For <see cref="MemberKind.Input"/>: the parameter.</summary>
    public string? Literal { get; init; }

    /// <summary>True for a <c>required</c> property, which can only be set while the object is created.</summary>
    public bool IsRequired { get; init; }

    /// <summary>For <see cref="MemberKind.Unflattened"/>: true when the object created is a struct, which is never null.</summary>
    public bool IsStruct { get; init; }

    /// <summary>For collections: the order to read the items in, or null to read them as they come.</summary>
    public ItemOrder? Order { get; init; }

    /// <summary>For nested kinds: the properties each nested object takes from the one created here.</summary>
    public EquatableArray<ParentKey> ParentKeys { get; init; }

    /// <summary>The value read from <paramref name="root"/>, the variable that holds the source.</summary>
    public string Read(string root) => SourceName.Length == 0 ? root : root + "." + SourceName;

    /// <summary>A member with nothing set but its name and kind, for the kinds that don't convert a property's value.</summary>
    public static MemberMap Of(string destinationName, MemberKind kind) => new(
        DestinationName: destinationName,
        SourceName: string.Empty,
        Kind: kind,
        IsArgument: false,
        CanUpdate: false,
        Converter: null,
        Enum: null,
        Builtin: null,
        SourceShape: CollectionShape.None,
        DestinationShape: CollectionShape.None,
        SourceTypeName: null,
        SourceItemKey: null,
        SourceItemName: null,
        DestinationItemKey: null,
        DestinationItemName: null,
        CheckNull: false,
        CheckItemNull: false,
        NullGuards: EquatableArray<string>.Empty,
        GuardTypeName: null,
        Parts: EquatableArray<MemberMap>.Empty,
        Labels: new MemberLabels(string.Empty, string.Empty, string.Empty, string.Empty),
        Location: null);
}
