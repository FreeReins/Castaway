using System.Collections.Generic;
using Castaway.Model;
using Castaway.Parsing;

namespace Castaway.Emit;

/// <summary>
/// Writes the private methods that map a collection item by item: a plain loop over a known count, with no LINQ,
/// delegates or generic dispatch. One method per source type, built type and item mapping.
/// </summary>
internal sealed class CollectionHelpers
{
    private readonly Dictionary<string, string> names = new();
    private readonly List<(string Name, MemberMap Member, string Method)> pending = new();
    private readonly bool useMarshal;

    public CollectionHelpers(bool useMarshal) => this.useMarshal = useMarshal;

    /// <summary>The type a destination collection is built as: an array, a list or a set.</summary>
    public static string BuiltType(MemberMap member) =>
        TypeFacts.BuildsArray(member.DestinationShape) ? member.DestinationItemName + "[]"
        : TypeFacts.BuildsSet(member.DestinationShape) ? TypeNames.HashSet(member.DestinationItemName!)
        : TypeNames.List(member.DestinationItemName!);

    /// <summary>The name of the helper that maps <paramref name="member"/>'s items with <paramref name="method"/>.</summary>
    public string NameFor(MemberMap member, string method)
    {
        var key = $"{member.SourceTypeName}|{BuiltType(member)}|{member.CheckItemNull}|{method}";
        if (!names.TryGetValue(key, out var name))
        {
            name = "MapCollection" + (names.Count + 1);
            names.Add(key, name);
            pending.Add((name, member, method));
        }

        return name;
    }

    public void WriteAll(CodeWriter code)
    {
        foreach (var (name, member, method) in pending)
        {
            code.Line();
            Write(code, name, member, method);
        }
    }

    private void Write(CodeWriter code, string name, MemberMap member, string method)
    {
        var shape = member.SourceShape;
        var buildsSet = TypeFacts.BuildsSet(member.DestinationShape);

        // HashSet<T>(int capacity) isn't in netstandard2.0, so a set never needs the count.
        var count = buildsSet ? null : shape switch
        {
            CollectionShape.Array => "source.Length",
            CollectionShape.IEnumerable or CollectionShape.OtherEnumerable => null,
            _ => "source.Count",
        };
        var indexable = !buildsSet
            && shape is CollectionShape.Array or CollectionShape.List or CollectionShape.IList or CollectionShape.IReadOnlyList;
        var map = member.CheckItemNull ? $"item == null ? null : {method}(item)" : $"{method}(item)";

        code.Open($"private static {BuiltType(member)} {name}({member.SourceTypeName} source)");
        if (count is not null)
        {
            code.Line($"var count = {count};");
        }

        var store = WriteResult(code, member, count is not null);
        if (indexable)
        {
            WriteIndexLoop(code, shape, string.Format(store, map));
        }
        else
        {
            WriteForEach(code, string.Format(store, map), store.Contains("[i]"));
        }

        code.Line(TypeFacts.BuildsArray(member.DestinationShape) && count is null ? "return result.ToArray();" : "return result;");
        code.Close();
    }

    /// <summary>
    /// Declares <c>result</c> and returns how one mapped item is stored in it: by index into an array or span when
    /// the count is known, otherwise by <c>Add</c>.
    /// </summary>
    private string WriteResult(CodeWriter code, MemberMap member, bool counted)
    {
        var item = member.DestinationItemName!;
        if (TypeFacts.BuildsSet(member.DestinationShape))
        {
            code.Line($"var result = new {TypeNames.HashSet(item)}();");
            return "result.Add({0});";
        }

        if (TypeFacts.BuildsArray(member.DestinationShape) && counted)
        {
            code.Line($"var result = new {item}[count];");
            return "result[i] = {0};";
        }

        if (!TypeFacts.BuildsArray(member.DestinationShape) && counted && useMarshal)
        {
            code.Line($"var result = new {TypeNames.List(item)}(count);");
            code.Line($"{TypeNames.Marshal}.SetCount(result, count);");
            code.Line($"var target = {TypeNames.Marshal}.AsSpan(result);");
            return "target[i] = {0};";
        }

        code.Line($"var result = new {TypeNames.List(item)}({(counted ? "count" : string.Empty)});");
        return "result.Add({0});";
    }

    /// <summary>A <c>for</c> loop; over a span for a <c>List&lt;T&gt;</c> when the framework allows it.</summary>
    private void WriteIndexLoop(CodeWriter code, CollectionShape shape, string store)
    {
        var items = "source";
        var bound = "count";
        if (shape == CollectionShape.Array)
        {
            bound = "source.Length";
        }
        else if (shape == CollectionShape.List && useMarshal)
        {
            code.Line($"var items = {TypeNames.Marshal}.AsSpan(source);");
            items = "items";
            bound = "items.Length";
        }

        code.Open($"for (var i = 0; i < {bound}; i++)");
        code.Line($"var item = {items}[i];");
        code.Line(store);
        code.Close();
    }

    private static void WriteForEach(CodeWriter code, string store, bool indexed)
    {
        if (indexed)
        {
            code.Line("var i = 0;");
        }

        code.Open("foreach (var item in source)");
        code.Line(store);
        if (indexed)
        {
            code.Line("i++;");
        }

        code.Close();
    }
}
