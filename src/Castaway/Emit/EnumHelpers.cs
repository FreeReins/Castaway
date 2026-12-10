using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// Writes enum conversions: a private <c>switch</c> method per pair of types for the mapping methods, and an
/// expression of <c>?:</c> for projections, which a database provider can translate to <c>CASE</c>. A string read as an
/// enum calls its method in projections too, which Entity Framework runs on the rows it reads: the fallback to
/// <c>Enum.Parse</c> needs a <c>typeof</c>, which it won't take in a query.
/// </summary>
internal sealed class EnumHelpers
{
    private const string Enum = "global::System.Enum";

    private readonly Dictionary<string, string> names = new();
    private readonly List<(string Name, EnumConversion Conversion)> pending = new();

    /// <summary>
    /// The value of an enum member read from <paramref name="read"/>: a cast or a helper call, null when the source is
    /// null and the destination can hold it.
    /// </summary>
    public string Convert(MemberMap member, string read)
    {
        var conversion = member.Enum!;
        var value = member.CheckNull && conversion.FromEnum ? read + ".Value" : read;
        var converted = conversion.Mode == EnumMode.Cast ? $"({conversion.To}){value}" : $"{NameFor(conversion)}({value})";
        return member.CheckNull ? $"{read} is null ? {conversion.Null} : {converted}" : converted;
    }

    /// <summary>The method that converts one value, for a collection's items.</summary>
    public string NameFor(EnumConversion conversion)
    {
        if (!names.TryGetValue(conversion.Key, out var name))
        {
            name = "MapEnum" + (names.Count + 1);
            names.Add(conversion.Key, name);
            pending.Add((name, conversion));
        }

        return name;
    }

    /// <summary>The expression-tree form of <see cref="Convert"/>, with <c>==</c> for the null check.</summary>
    public string Project(MemberMap member, string read)
    {
        var conversion = member.Enum!;
        var value = member.CheckNull && conversion.FromEnum ? read + ".Value" : read;
        var converted = Expression(conversion, value);
        return member.CheckNull ? $"{read} == null ? {conversion.Null} : {converted}" : converted;
    }

    /// <summary>
    /// <c>value == A.X ? B.X : ...</c>, one case per line, ending in a cast for a value with no name (an expression
    /// can't throw). An enum to a string is just <c>ToString</c>, which Entity Framework Core translates itself.
    /// </summary>
    public string Expression(EnumConversion conversion, string value)
    {
        if (conversion.Mode == EnumMode.ToText)
        {
            return value + ".ToString()";
        }

        if (conversion.Mode == EnumMode.FromText)
        {
            return $"{NameFor(conversion)}({value})";
        }

        var text = string.Empty;
        if (conversion.Mode != EnumMode.Cast)
        {
            foreach (var item in conversion.Cases)
            {
                text += $"{value} == {item.From} ? {item.To}\n    : ";
            }
        }

        return text + $"({conversion.To}){value}";
    }

    public void WriteAll(CodeWriter code)
    {
        foreach (var (name, conversion) in pending)
        {
            code.Line();
            if (conversion.Mode == EnumMode.Cast)
            {
                code.Line(TypeNames.AggressiveInlining);
                code.Open($"private static {conversion.To} {name}({conversion.From} value)");
                code.Line($"return ({conversion.To})value;");
                code.Close();
                continue;
            }

            code.Open($"private static {conversion.To} {name}({conversion.From} value)");
            code.Open("switch (value)");
            foreach (var item in conversion.Cases)
            {
                code.Line($"case {item.From}:");
                code.Line($"    return {item.To};");
            }

            code.Line("default:");
            code.Line(conversion.Mode == EnumMode.ByName
                ? $"    throw new global::System.ArgumentOutOfRangeException(nameof(value), value, \"{Unnamed(conversion)}\");"
                : $"    return {Fallback(conversion)};");
            code.Close();
            code.Close();
        }
    }

    /// <summary>What a value with no case becomes.</summary>
    private static string Fallback(EnumConversion conversion) =>
        conversion.Mode == EnumMode.ToText ? "value.ToString()" : $"({conversion.To}){Enum}.Parse(typeof({conversion.To}), value)";

    private static string Unnamed(EnumConversion conversion) =>
        $"The value has no name in {Short(conversion.From)}, so it can't be mapped to {Short(conversion.To)} by name.";

    private static string Short(string name) => name.Replace("global::", string.Empty);
}
