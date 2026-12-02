namespace Castaway.Model;

/// <summary>How one destination property gets its value.</summary>
internal enum MemberKind
{
    /// <summary><c>X = source.X</c>.</summary>
    Direct,

    /// <summary>A collection of plain values, copied so the two objects never share it.</summary>
    CopyCollection,

    /// <summary>A single value whose type has its own generated mapping.</summary>
    Nested,

    /// <summary>A collection whose items have their own generated mapping.</summary>
    NestedCollection,

    /// <summary>A static method named by <c>[MapWith]</c>.</summary>
    Converter,

    /// <summary>
    /// A constructor argument with no value, which an error has already reported. It gets the type's default value
    /// so the rest of the generated code still compiles.
    /// </summary>
    Missing,
}
