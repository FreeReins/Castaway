namespace Castaway.Parsing;

/// <summary>The kinds of value that convert, grouped by how they're written as text.</summary>
internal enum ValueKind
{
    None,

    /// <summary>Integers and <c>decimal</c>: exact with the invariant culture's default format.</summary>
    Integer,

    /// <summary><c>float</c> and <c>double</c>, written with <c>"R"</c> so .NET Framework keeps every digit too.</summary>
    Real,

    /// <summary><c>bool</c>, <c>char</c> and <c>Guid</c>, whose text doesn't depend on the culture.</summary>
    Plain,

    DateTime,
    DateTimeOffset,
    TimeSpan,
    DateOnly,
    TimeOnly,
}
