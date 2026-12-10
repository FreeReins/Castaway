using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// Writes built-in conversions (<see cref="BuiltinConversion"/>). A single value is converted inline, in mapping
/// methods and projections alike; a collection's items go through a private method per pair of types, which the
/// collection helpers call for each item.
/// </summary>
internal sealed class BuiltinHelpers
{
    private readonly Dictionary<string, string> names = new();
    private readonly List<(string Name, BuiltinConversion Conversion)> pending = new();

    /// <summary>
    /// The converted value read from <paramref name="read"/>, null when the source is null and the destination can
    /// hold it. <paramref name="isNull"/> is the null check: <c>is null</c>, or <c>== null</c> in an expression tree.
    /// </summary>
    public static string Convert(MemberMap member, string read, string isNull)
    {
        var conversion = member.Builtin!;
        var value = member.CheckNull && conversion.FromValue ? read + ".Value" : read;
        var converted = conversion.Apply(value);
        return member.CheckNull ? $"{read} {isNull} ? {conversion.Null} : {converted}" : converted;
    }

    /// <summary>The method that converts one value, for a collection's items.</summary>
    public string NameFor(BuiltinConversion conversion)
    {
        if (!names.TryGetValue(conversion.Key, out var name))
        {
            name = "MapValue" + (names.Count + 1);
            names.Add(conversion.Key, name);
            pending.Add((name, conversion));
        }

        return name;
    }

    public void WriteAll(CodeWriter code)
    {
        foreach (var (name, conversion) in pending)
        {
            code.Line();
            code.Line(TypeNames.AggressiveInlining);
            code.Open($"private static {conversion.To} {name}({conversion.From} value)");
            code.Line($"return {conversion.Apply("value")};");
            code.Close();
        }
    }
}
