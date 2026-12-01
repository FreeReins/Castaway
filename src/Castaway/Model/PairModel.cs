namespace Castaway.Model;

/// <summary>One <c>[MapsTo]</c>: the two types, which directions to write, and the members of each.</summary>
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
    LocationInfo? Location);
