using System.Collections.Generic;
using Castaway.Model;
using Castaway.Parsing;

namespace Castaway.Emit;

/// <summary>
/// Writes the expression that fills one member of a mapping method, reading from <c>source</c>: a property, a
/// conversion, a call to another mapping or to a helper that maps a collection.
/// </summary>
internal sealed class ValueWriter
{
    private readonly IMappingCalls calls;
    private readonly CollectionHelpers helpers;
    private readonly EnumHelpers enums;
    private readonly BuiltinHelpers builtins;

    public ValueWriter(IMappingCalls calls, CollectionHelpers helpers, EnumHelpers enums, BuiltinHelpers builtins)
    {
        this.calls = calls;
        this.helpers = helpers;
        this.enums = enums;
        this.builtins = builtins;
    }

    /// <summary>The expression that fills <paramref name="member"/>, or null when there's none (CAST005).</summary>
    public string? Value(MemberMap member)
    {
        if (member.Kind == MemberKind.Missing)
        {
            return null;
        }

        if (member.Kind == MemberKind.Direct)
        {
            return "source." + NullConditional(member);
        }

        if (member.Kind == MemberKind.Unflattened)
        {
            return Unflattened(member);
        }

        if (member.Kind is MemberKind.Constant or MemberKind.Input)
        {
            return member.Literal;
        }

        var value = Converted(member, member.Read("source"));
        if (value is null || member.NullGuards.Count == 0)
        {
            return value;
        }

        var checks = new List<string>();
        foreach (var guard in member.NullGuards)
        {
            checks.Add($"source.{guard} is null");
        }

        var empty = member.GuardTypeName is null ? "null" : $"default({member.GuardTypeName})";
        return $"{string.Join(" || ", checks)} ? {empty} : {value}";
    }

    /// <summary>
    /// <c>new Customer { Name = source.CustomerName }</c>, over several lines, for an object unflattening rebuilds. A
    /// part with no value (CAST005) is left out.
    /// </summary>
    public string Unflattened(MemberMap member)
    {
        var lines = new List<string> { "new " + member.DestinationItemName, "{" };
        foreach (var part in member.Parts)
        {
            if (Value(part) is { } value)
            {
                lines.Add("    " + Indent($"{part.DestinationName} = {value},"));
            }
        }

        lines.Add("}");
        return string.Join("\n", lines);
    }

    /// <summary>The path with <c>?.</c> after each part that's checked for null: <c>Customer?.Name</c>.</summary>
    private static string NullConditional(MemberMap member)
    {
        var path = member.SourceName;
        for (var i = member.NullGuards.Count - 1; i >= 0; i--)
        {
            var end = member.NullGuards[i].Length;
            path = path.Substring(0, end) + "?" + path.Substring(end);
        }

        return path;
    }

    /// <summary>The value of a member that isn't a plain read, before any null guard of a flattened path.</summary>
    private string? Converted(MemberMap member, string read)
    {
        if (member.Kind == MemberKind.Converter)
        {
            return $"{member.Converter}({read})";
        }

        if (member.Kind == MemberKind.Enum)
        {
            return enums.Convert(member, read);
        }

        if (member.Kind == MemberKind.EnumCollection)
        {
            return OrNull(member, read, helpers.Call(member, new MappingCall(enums.NameFor(member.Enum!)), read));
        }

        if (member.Kind == MemberKind.Builtin)
        {
            return BuiltinHelpers.Convert(member, read, "is null");
        }

        if (member.Kind == MemberKind.BuiltinCollection)
        {
            return OrNull(member, read, helpers.Call(member, new MappingCall(builtins.NameFor(member.Builtin!)), read));
        }

        if (member.Kind == MemberKind.CopyCollection)
        {
            return OrNull(member, read, Copy(member, Items(member, read)));
        }

        return calls.Find(member) is { } call
            ? OrNull(member, read, member.Kind == MemberKind.Nested ? call.Map(read) : helpers.Call(member, call, Items(member, read)))
            : null;
    }

    /// <summary>What a collection's helper reads: the collection, or its items in the order <c>[MapOrderBy]</c> gives.</summary>
    public static string Items(MemberMap member, string read) => member.Order is { } order ? order.Apply(read, "item") : read;

    /// <summary>Copies plain values with the framework's own bulk copy (an array copy underneath).</summary>
    private static string Copy(MemberMap member, string read) =>
        TypeFacts.BuildsArray(member.DestinationShape)
            ? $"{TypeNames.ToArray}({read})"
            : $"new {CollectionHelpers.BuiltType(member)}({read})";

    private static string OrNull(MemberMap member, string read, string value) =>
        member.CheckNull ? $"{read} is null ? null : {value}" : value;

    /// <summary>Indents every line after the first by one level, for text placed inside another.</summary>
    private static string Indent(string text) => text.Replace("\n", "\n    ");
}
