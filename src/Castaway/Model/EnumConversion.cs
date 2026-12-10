namespace Castaway.Model;

/// <summary>A conversion between two enums, or between an enum and a <c>string</c>.</summary>
/// <param name="Mode">How the value is converted.</param>
/// <param name="From">The type read, without <c>?</c>, as written in code.</param>
/// <param name="To">The type written, without <c>?</c>, as written in code.</param>
/// <param name="Cases">
/// The values that convert by name, one per source value. A value with no case is cast (<see cref="EnumMode.ByName"/>
/// throws instead outside expression trees), written with <c>ToString</c>, or parsed with <c>Enum.Parse</c>.
/// </param>
internal sealed record EnumConversion(EnumMode Mode, string From, string To, EquatableArray<EnumCase> Cases)
{
    /// <summary>The key that identifies the helper method writing this conversion.</summary>
    public string Key => $"{Mode}|{From}|{To}";

    /// <summary>A null of the destination's nullable type: <c>(B?)null</c>, or <c>null</c> for a string.</summary>
    public string Null => Mode == EnumMode.ToText ? "null" : $"({To}?)null";

    /// <summary>True when the source is an enum, so a nullable one is read through <c>.Value</c>.</summary>
    public bool FromEnum => Mode != EnumMode.FromText;
}
