namespace Castaway.Model;

/// <summary>How an enum, or a string read as one, is converted.</summary>
internal enum EnumMode
{
    /// <summary>Every name has the same number on both enums, so the value is cast.</summary>
    Cast,

    /// <summary>Each value goes to the destination's member with the same name.</summary>
    ByName,

    /// <summary>An enum to its name, as a <c>string</c>.</summary>
    ToText,

    /// <summary>A <c>string</c> to the enum member with that name.</summary>
    FromText,
}
