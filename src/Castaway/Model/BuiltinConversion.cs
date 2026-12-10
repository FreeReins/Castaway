namespace Castaway.Model;

/// <summary>
/// A conversion the framework already has: a value to its text, text parsed back to a value, or between
/// <c>DateTime</c> and <c>DateOnly</c> or <c>TimeSpan</c> and <c>TimeOnly</c>.
/// </summary>
/// <param name="From">The type read, without <c>?</c>, as written in code.</param>
/// <param name="To">The type written, without <c>?</c>, as written in code.</param>
/// <param name="Template">The expression that converts a value that isn't null, with <c>{0}</c> where the value goes.</param>
/// <param name="FromValue">True when the type read is a value type, so a nullable one is read through <c>.Value</c>.</param>
/// <param name="ToText">True when the type written is <c>string</c>.</param>
internal sealed record BuiltinConversion(string From, string To, string Template, bool FromValue, bool ToText)
{
    /// <summary>The key that identifies the helper method writing this conversion.</summary>
    public string Key => $"{From}|{To}";

    /// <summary>A null of the destination's nullable type: <c>(int?)null</c>, or <c>null</c> for a string.</summary>
    public string Null => ToText ? "null" : $"({To}?)null";

    /// <summary>The conversion of <paramref name="value"/>.</summary>
    public string Apply(string value) => Template.Replace("{0}", value);
}
