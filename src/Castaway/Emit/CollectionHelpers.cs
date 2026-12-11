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
    private readonly List<(string Name, MemberMap Member, MappingCall Call)> pending = new();
    private readonly GeneratorOptions options;
    private readonly bool useMarshal;

    public CollectionHelpers(GeneratorOptions options)
    {
        this.options = options;
        useMarshal = options.UseCollectionsMarshal;
    }

    /// <summary>The type a destination collection is built as: an array, a list or a set.</summary>
    public static string BuiltType(MemberMap member) =>
        TypeFacts.BuildsArray(member.DestinationShape) ? member.DestinationItemName + "[]"
        : TypeFacts.BuildsSet(member.DestinationShape) ? TypeNames.HashSet(member.DestinationItemName!)
        : TypeNames.List(member.DestinationItemName!);

    /// <summary>The call that maps the items of <paramref name="read"/>, a collection of <paramref name="member"/>'s type.</summary>
    public string Call(MemberMap member, MappingCall call, string read) => $"{NameFor(member, call)}({read}{call.Arguments})";

    /// <summary>The name of the helper that maps <paramref name="member"/>'s items with <paramref name="call"/>.</summary>
    private string NameFor(MemberMap member, MappingCall call)
    {
        var key = $"{member.SourceTypeName}|{BuiltType(member)}|{member.CheckItemNull}|{call.Method}|{call.Parameters}";
        if (!names.TryGetValue(key, out var name))
        {
            name = "MapCollection" + (names.Count + 1);
            names.Add(key, name);
            pending.Add((name, member, call));
        }

        return name;
    }

    /// <summary>
    /// Names every helper the ones asked for so far will call, so helpers asked for later are numbered after them.
    /// </summary>
    public void NameAll()
    {
        // Naming a fast path can add another helper, so the list may grow while it's read.
        for (var i = 0; i < pending.Count; i++)
        {
            var (_, member, call) = pending[i];
            if (HasFastPaths(member))
            {
                NameFor(AsList(member), call);
                NameFor(AsArray(member), call);
            }
        }
    }

    public void WriteAll(CodeWriter code)
    {
        // Writing a helper can add another (see WriteFastPaths), so the list may grow while it's read.
        for (var i = 0; i < pending.Count; i++)
        {
            var (name, member, call) = pending[i];
            code.Line();
            Write(code, name, member, call);
        }
    }

    private void Write(CodeWriter code, string name, MemberMap member, MappingCall call)
    {
        var map = member.CheckItemNull ? $"item is null ? null : {call.MapItem("item")}" : call.MapItem("item");
        code.Open($"private static {BuiltType(member)} {name}({member.SourceTypeName} source{call.Parameters})");
        if (HasFastPaths(member))
        {
            WriteFastPaths(code, member, call);
        }

        if (Count(member) is { } count)
        {
            code.Line($"var count = {count};");
            WriteBody(code, member, map, counted: true);
        }
        else if (options.UseNonEnumeratedCount && member.SourceShape is CollectionShape.IEnumerable or CollectionShape.OtherEnumerable)
        {
            // Most enumerables are collections underneath: when the count is known, build the result at its size.
            code.Open($"if ({TypeNames.TryGetNonEnumeratedCount}(source, out var count))");
            WriteBody(code, member, map, counted: true);
            code.Close();
            code.Open("else");
            WriteBody(code, member, map, counted: false);
            code.Close();
        }
        else
        {
            WriteBody(code, member, map, counted: false);
        }

        code.Close();
    }

    /// <summary>
    /// An interface usually holds a list or an array. Mapping those through their own helpers reads items without an
    /// interface call per item or a boxed enumerator.
    /// </summary>
    private void WriteFastPaths(CodeWriter code, MemberMap member, MappingCall call)
    {
        WriteFastPath(code, AsList(member), call, "list");
        WriteFastPath(code, AsArray(member), call, "array");
    }

    private void WriteFastPath(CodeWriter code, MemberMap read, MappingCall call, string local)
    {
        code.Open($"if (source is {read.SourceTypeName} {local})");
        code.Line($"return {NameFor(read, call)}({local}{call.Passed});");
        code.Close();
    }

    private static bool HasFastPaths(MemberMap member) =>
        member.SourceShape is CollectionShape.IEnumerable or CollectionShape.ICollection or CollectionShape.IList
            or CollectionShape.IReadOnlyCollection or CollectionShape.IReadOnlyList;

    private static MemberMap AsList(MemberMap member) =>
        member with { SourceShape = CollectionShape.List, SourceTypeName = TypeNames.List(member.SourceItemName!) };

    private static MemberMap AsArray(MemberMap member) =>
        member with { SourceShape = CollectionShape.Array, SourceTypeName = member.SourceItemName + "[]" };

    /// <summary>How to read the source's count, or null when it isn't known or isn't needed.</summary>
    private string? Count(MemberMap member)
    {
        // HashSet<T>(int capacity) isn't in netstandard2.0, so a set needs the count only where that exists.
        if (TypeFacts.BuildsSet(member.DestinationShape) && !options.UseSetCapacity)
        {
            return null;
        }

        return member.SourceShape switch
        {
            CollectionShape.Array => "source.Length",
            CollectionShape.IEnumerable or CollectionShape.OtherEnumerable => null,
            _ => "source.Count",
        };
    }

    /// <summary>Builds and returns <c>result</c>; <paramref name="counted"/> means a local <c>count</c> is in scope.</summary>
    private void WriteBody(CodeWriter code, MemberMap member, string map, bool counted)
    {
        var shape = member.SourceShape;
        var buildsArray = TypeFacts.BuildsArray(member.DestinationShape);
        if (counted && buildsArray)
        {
            // An empty array can't change, so every empty result can be the same one.
            code.Open("if (count == 0)");
            code.Line($"return {TypeNames.EmptyArray(member.DestinationItemName!)};");
            code.Close();
        }

        var store = WriteResult(code, member, counted);
        var indexable = counted
            && shape is CollectionShape.Array or CollectionShape.List or CollectionShape.IList or CollectionShape.IReadOnlyList;
        if (indexable)
        {
            WriteIndexLoop(code, shape, string.Format(store, map));
        }
        else
        {
            WriteForEach(code, string.Format(store, map), store.Contains("[i]"));
        }

        code.Line(buildsArray && !counted ? "return result.ToArray();" : "return result;");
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
            code.Line($"var result = new {TypeNames.HashSet(item)}({(counted ? "count" : string.Empty)});");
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
