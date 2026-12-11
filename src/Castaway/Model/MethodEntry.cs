namespace Castaway.Model;

/// <summary>One generated mapping method, found by the types it maps between.</summary>
/// <param name="SourceKey">The type mapped from, as <see cref="Parsing.TypeFacts.Key"/> names it.</param>
/// <param name="DestinationKey">The type mapped to.</param>
/// <param name="Method">The method, qualified with its class, ready to call.</param>
/// <param name="Updates">True when the method has an overload that updates an existing object.</param>
/// <param name="Key">The property that identifies the destination's objects, or null when there's none.</param>
/// <param name="Reads">The source type, as written in code.</param>
/// <param name="Creates">The destination type, as written in code after <c>new</c>.</param>
/// <param name="AreClasses">True when both types are classes, so an object can be shared, and not only copied.</param>
/// <param name="Inputs">The parameters it takes besides the source.</param>
/// <param name="Members">The members the method fills, so a projection can write them inline.</param>
internal sealed record MethodEntry(
    string SourceKey,
    string DestinationKey,
    string Method,
    bool Updates,
    ItemKey? Key,
    string Reads,
    string Creates,
    bool AreClasses,
    EquatableArray<MethodInput> Inputs,
    EquatableArray<MemberMap> Members);
