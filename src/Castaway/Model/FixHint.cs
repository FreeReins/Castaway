using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Castaway.Model;

/// <summary>
/// What a quick fix needs that the diagnostic's location doesn't give: the type to add a member to, as a
/// documentation ID, and the member's name. It goes into the diagnostic's properties, under keys that
/// Castaway.CodeFixes reads by the same names.
/// </summary>
internal sealed record FixHint(string TypeId, string Name)
{
    public const string TypeKey = "CastawayType";
    public const string NameKey = "CastawayName";

    public static FixHint? For(ISymbol type, string name) =>
        DocumentationCommentId.CreateDeclarationId(type) is { Length: > 0 } id ? new FixHint(id, name) : null;

    public ImmutableDictionary<string, string?> ToProperties() =>
        ImmutableDictionary<string, string?>.Empty.Add(TypeKey, TypeId).Add(NameKey, Name);
}
