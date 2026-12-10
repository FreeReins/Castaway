namespace Castaway.Model;

/// <summary>One <c>case</c> of an enum conversion: the value read and the value written, both as written in code.</summary>
internal sealed record EnumCase(string From, string To);
