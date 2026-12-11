namespace Castaway.Model;

/// <summary>One <c>[MapsTo]</c>: the two types, which directions to write, and the members of each.</summary>
/// <remarks><c>ToKey</c> and <c>FromKey</c> identify the target's and the source's objects, when they have a key. <c>TypesArePublic</c> says whether the methods can be public, and <c>AreClasses</c> whether
/// neither type is a struct.</remarks>
internal sealed record PairModel(
    string SourceName,
    string TargetName,
    string SourceKey,
    string TargetKey,
    string SourceShortName,
    string TargetShortName,
    bool EmitTo,
    bool EmitFrom,
    string? ToMethod,
    string? FromMethod,
    EquatableArray<MemberMap> ToMembers,
    EquatableArray<MemberMap> FromMembers,
    EquatableArray<MethodInput> ToInputs,
    EquatableArray<MethodInput> FromInputs,
    ItemKey? ToKey,
    ItemKey? FromKey,
    MethodAccess Access,
    bool TypesArePublic,
    bool AreClasses,
    bool PreserveReferences,
    LocationInfo? Location);
