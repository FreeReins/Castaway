namespace Castaway.Model;

/// <summary>One destination property or constructor argument, and how to fill it.</summary>
/// <param name="DestinationName">The property written, or the constructor parameter.</param>
/// <param name="SourceName">The property read.</param>
/// <param name="Kind">How the value is converted.</param>
/// <param name="IsArgument">True when the value is passed to the constructor rather than set in the initializer.</param>
/// <param name="Converter">For <see cref="MemberKind.Converter"/>: the qualified static method.</param>
/// <param name="SourceShape">For collections: the kind of collection read.</param>
/// <param name="DestinationShape">For collections: the kind of collection written.</param>
/// <param name="SourceTypeName">For nested collections: the source collection type, as written in code.</param>
/// <param name="SourceItemKey">For nested kinds: the source item type, to look up the mapping method.</param>
/// <param name="SourceItemName">For collections: the source item type, as written in code.</param>
/// <param name="DestinationItemKey">For nested kinds: the destination item type, to look up the mapping method.</param>
/// <param name="DestinationItemName">For collections: the destination item type, as written in code.</param>
/// <param name="CheckNull">True when the source value may be null and null is passed on.</param>
/// <param name="CheckItemNull">True when collection items may be null and null is passed on.</param>
/// <param name="Labels">Names for messages.</param>
/// <param name="Location">Where to report a problem with this member.</param>
internal sealed record MemberMap(
    string DestinationName,
    string SourceName,
    MemberKind Kind,
    bool IsArgument,
    string? Converter,
    CollectionShape SourceShape,
    CollectionShape DestinationShape,
    string? SourceTypeName,
    string? SourceItemKey,
    string? SourceItemName,
    string? DestinationItemKey,
    string? DestinationItemName,
    bool CheckNull,
    bool CheckItemNull,
    MemberLabels Labels,
    LocationInfo? Location);
