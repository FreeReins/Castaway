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

    /// <summary>An enum to another enum by name, or between an enum and a <c>string</c>.</summary>
    Enum,

    /// <summary>A collection whose items convert as <see cref="Enum"/> does.</summary>
    EnumCollection,

    /// <summary>A conversion the framework has: to and from text, or between dates and times.</summary>
    Builtin,

    /// <summary>A collection whose items convert as <see cref="Builtin"/> does.</summary>
    BuiltinCollection,

    /// <summary>
    /// An object rebuilt from flattened values, the way back from flattening:
    /// <c>Customer = new Customer { Name = source.CustomerName }</c>. Its properties are in <see cref="MemberMap.Parts"/>.
    /// </summary>
    Unflattened,

    /// <summary>A fixed value from <c>[MapValue]</c>, in <see cref="MemberMap.Literal"/>.</summary>
    Constant,

    /// <summary>A value the caller gives, from the parameter in <see cref="MemberMap.Literal"/>.</summary>
    Input,

    /// <summary>
    /// A constructor argument with no value, which an error has already reported. It gets the type's default value
    /// so the rest of the generated code still compiles.
    /// </summary>
    Missing,
}
