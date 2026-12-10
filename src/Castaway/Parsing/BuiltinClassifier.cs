using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// Converts with what the framework already has: numbers, <c>bool</c>, <c>char</c>, <c>Guid</c> and dates and times
/// to their text and back, with the invariant culture and formats that keep every value (<c>"O"</c> for dates,
/// <c>"R"</c> for <c>float</c> and <c>double</c>), and <c>DateTime</c> to <c>DateOnly</c> and <c>TimeSpan</c> to
/// <c>TimeOnly</c>, both ways.
/// </summary>
internal static class BuiltinClassifier
{
    private const string Invariant = "global::System.Globalization.CultureInfo.InvariantCulture";

    private const string RoundtripKind = "global::System.Globalization.DateTimeStyles.RoundtripKind";

    /// <summary>
    /// True when <paramref name="from"/> to <paramref name="to"/> is a built-in conversion. <paramref name="conversion"/>
    /// is then what to write, or null when a diagnostic says why it can't be. <paramref name="allowNullable"/> is false
    /// for collection items, which convert only when neither is a <c>Nullable&lt;T&gt;</c>.
    /// </summary>
    public static bool TryClassify(
        ITypeSymbol from,
        ITypeSymbol to,
        bool allowNullable,
        (string From, string To) labels,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        out BuiltinConversion? conversion)
    {
        conversion = null;
        var fromCore = TypeFacts.Core(from);
        var toCore = TypeFacts.Core(to);
        if (!allowNullable && (!ReferenceEquals(fromCore, from) || !ReferenceEquals(toCore, to)))
        {
            return false;
        }

        var toName = TypeFacts.NonNullCodeName(toCore);
        if (Template(fromCore, toCore, toName) is not { } template)
        {
            return false;
        }

        if (TypeFacts.MayBeNull(from) && !TypeFacts.IsNullable(to))
        {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NullableToNonNullable, location, labels.From, labels.To));
            return true;
        }

        conversion = new BuiltinConversion(
            TypeFacts.NonNullCodeName(fromCore), toName, template, fromCore.IsValueType, toCore.SpecialType == SpecialType.System_String);
        return true;
    }

    /// <summary>The expression converting <c>{0}</c>, or null when there's no built-in conversion.</summary>
    private static string? Template(ITypeSymbol from, ITypeSymbol to, string toName)
    {
        if (to.SpecialType == SpecialType.System_String)
        {
            return Format(from);
        }

        if (from.SpecialType == SpecialType.System_String)
        {
            return Parse(to, toName);
        }

        return (Kind(from), Kind(to)) switch
        {
            (ValueKind.DateTime, ValueKind.DateOnly) => toName + ".FromDateTime({0})",
            (ValueKind.DateOnly, ValueKind.DateTime) => "{0}.ToDateTime(global::System.TimeOnly.MinValue)",
            (ValueKind.TimeSpan, ValueKind.TimeOnly) => toName + ".FromTimeSpan({0})",
            (ValueKind.TimeOnly, ValueKind.TimeSpan) => "{0}.ToTimeSpan()",
            _ => null,
        };
    }

    /// <summary>The value as text, in a form <see cref="Parse"/> reads back to the same value.</summary>
    private static string? Format(ITypeSymbol type) => Kind(type) switch
    {
        ValueKind.Integer => $"{{0}}.ToString({Invariant})",
        ValueKind.Real => $"{{0}}.ToString(\"R\", {Invariant})",
        ValueKind.Plain => "{0}.ToString()",
        ValueKind.DateTime or ValueKind.DateTimeOffset or ValueKind.DateOnly or ValueKind.TimeOnly => $"{{0}}.ToString(\"O\", {Invariant})",
        ValueKind.TimeSpan => $"{{0}}.ToString(\"c\", {Invariant})",
        _ => null,
    };

    /// <summary>Text read as a value; it throws, as <c>Parse</c> does, on text that isn't one.</summary>
    private static string? Parse(ITypeSymbol type, string name) => Kind(type) switch
    {
        ValueKind.Integer or ValueKind.Real or ValueKind.DateTimeOffset or ValueKind.DateOnly or ValueKind.TimeOnly or ValueKind.TimeSpan
            => $"{name}.Parse({{0}}, {Invariant})",
        ValueKind.Plain => $"{name}.Parse({{0}})",
        ValueKind.DateTime => $"{name}.Parse({{0}}, {Invariant}, {RoundtripKind})",
        _ => null,
    };

    private static ValueKind Kind(ITypeSymbol type)
    {
        switch (type.SpecialType)
        {
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Decimal:
                return ValueKind.Integer;
            case SpecialType.System_Single:
            case SpecialType.System_Double:
                return ValueKind.Real;
            case SpecialType.System_Boolean:
            case SpecialType.System_Char:
                return ValueKind.Plain;
            case SpecialType.System_DateTime:
                return ValueKind.DateTime;
        }

        var named = type as INamedTypeSymbol;
        return TypeFacts.IsNamed(named, "System.Guid") ? ValueKind.Plain
            : TypeFacts.IsNamed(named, "System.DateTimeOffset") ? ValueKind.DateTimeOffset
            : TypeFacts.IsNamed(named, "System.TimeSpan") ? ValueKind.TimeSpan
            : TypeFacts.IsNamed(named, "System.DateOnly") ? ValueKind.DateOnly
            : TypeFacts.IsNamed(named, "System.TimeOnly") ? ValueKind.TimeOnly
            : ValueKind.None;
    }
}
