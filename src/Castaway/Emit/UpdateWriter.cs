using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// Writes how an update method fills a nested object or a collection of mapped objects in place, keeping the objects
/// the destination already holds, such as entities Entity Framework tracks. An existing object is updated with its
/// own update method. A collection's items are matched by key (<see cref="ItemKey"/>) or, in a list with no key, by
/// position: matched items are updated, new ones added and the rest removed.
/// </summary>
internal sealed class UpdateWriter
{
    private const string Collection = "global::System.Collections.Generic.ICollection";
    private const string IList = "global::System.Collections.Generic.IList";

    private readonly Dictionary<string, string> names = new();
    private readonly List<(string Name, MemberMap Member, UpdateCall Call)> pending = new();
    private readonly CollectionHelpers helpers;

    public UpdateWriter(CollectionHelpers helpers) => this.helpers = helpers;

    /// <summary>
    /// Writes the statements that update <paramref name="member"/> of <paramref name="owner"/> in place, or returns
    /// false when it's simply assigned: a plain value, a type with no update method, a flattened value, or a
    /// collection that can't change.
    /// </summary>
    public bool TryWrite(CodeWriter code, MemberMap member, string owner, IMappingCalls calls)
    {
        if (member.NullGuards.Count > 0 || !MethodTable.NeedsMethod(member)
            || calls.FindUpdate(member) is not { } call)
        {
            return false;
        }

        var read = "source." + member.SourceName;
        var target = owner + "." + member.DestinationName;
        string create;
        string update;
        var readOnly = string.Empty;
        if (member.Kind == MemberKind.Nested)
        {
            create = call.Create.Map(read);
            update = call.Update(read, target);
        }
        else if (HelperFor(member, call) is { } helper)
        {
            create = helpers.Call(member, call.Create, ValueWriter.Items(member, read));
            update = $"{helper}({ValueWriter.Items(member, read)}, {target}{call.Create.Arguments});";

            // An interface can hold an array or a read-only wrapper, which is replaced instead.
            readOnly = member.DestinationShape is CollectionShape.IList or CollectionShape.ICollection or CollectionShape.ISet
                ? $" || {target}.IsReadOnly"
                : string.Empty;
        }
        else
        {
            return false;
        }

        if (member.CheckNull)
        {
            code.Open($"if ({read} is null)");
            code.Line($"{target} = null;");
            code.Close();
            code.Open($"else if ({target} is null{readOnly})");
        }
        else
        {
            code.Open($"if ({target} is null{readOnly})");
        }

        code.Line($"{target} = {create};");
        code.Close();
        code.Open("else");
        code.Line(update);
        code.Close();
        return true;
    }

    public void WriteAll(CodeWriter code)
    {
        foreach (var (name, member, call) in pending)
        {
            code.Line();
            if (call.Key is { } key)
            {
                WriteByKey(code, name, member, call, key);
            }
            else
            {
                WriteByPosition(code, name, member, call);
            }
        }
    }

    /// <summary>
    /// The helper that updates a collection of <paramref name="member"/>'s type in place, or null when it can't: only
    /// a collection that can add and remove can, and without a key only a list.
    /// </summary>
    private string? HelperFor(MemberMap member, UpdateCall call)
    {
        var shape = member.DestinationShape;
        var byKey = call.Key is not null
            && shape is CollectionShape.List or CollectionShape.IList or CollectionShape.ICollection or CollectionShape.HashSet or CollectionShape.ISet;
        if (!byKey && shape is not (CollectionShape.List or CollectionShape.IList))
        {
            return null;
        }

        var lookup = $"{member.SourceTypeName}|{member.DestinationItemName}|{member.CheckItemNull}|{byKey}|{Reorders(member)}|{call.Create}";
        if (!names.TryGetValue(lookup, out var name))
        {
            name = "UpdateCollection" + (names.Count + 1);
            names.Add(lookup, name);
            pending.Add((name, member, byKey ? call : call with { Key = null }));
        }

        return name;
    }

    /// <summary>True when the items have an order the destination keeps, so matched ones move to their place in it.</summary>
    private static bool Reorders(MemberMap member) =>
        member.Order is not null && member.DestinationShape is CollectionShape.List or CollectionShape.IList;

    /// <summary>
    /// Matches items by key. Destination items with no key or a repeated one, and nulls when items can be null, are
    /// removed first; a source item whose key matches updates that item, any other is added, and the destination
    /// items no source item matched are removed last. Items kept stay where they are, unless
    /// <c>[MapOrderBy]</c> gives an order: then the list is refilled in it.
    /// </summary>
    private static void WriteByKey(CodeWriter code, string name, MemberMap member, UpdateCall call, ItemKey key)
    {
        var item = member.DestinationItemName!;
        var plainItem = item.EndsWith("?") ? item.Substring(0, item.Length - 1) : item;
        code.Open($"private static void {name}({member.SourceTypeName} source, {Collection}<{item}> destination{call.Create.Parameters})");
        code.Line($"var existing = new global::System.Collections.Generic.Dictionary<{key.TypeName}, {plainItem}>(destination.Count);");
        code.Line($"var stale = new {TypeNames.List(item)}();");
        code.Open("foreach (var item in destination)");
        code.Open("if (item is null)");
        if (member.CheckItemNull)
        {
            code.Line("stale.Add(item);");
        }

        code.Line("continue;");
        code.Close();
        code.Line();
        var destinationKey = "item." + key.DestinationName;
        code.Open($"if ({(key.IsReference ? destinationKey + " is null || " : string.Empty)}existing.ContainsKey({destinationKey}))");
        code.Line("stale.Add(item);");
        code.Close();
        code.Open("else");
        code.Line($"existing.Add({destinationKey}, item);");
        code.Close();
        code.Close();
        code.Line();
        code.Open("foreach (var item in stale)");
        code.Line("destination.Remove(item);");
        code.Close();
        code.Line();
        var add = "destination";
        if (Reorders(member))
        {
            add = "ordered";
            code.Line($"var ordered = new {TypeNames.List(item)}(destination.Count);");
        }

        code.Open("foreach (var item in source)");
        if (member.CheckItemNull)
        {
            code.Open("if (item is null)");
            code.Line($"{add}.Add(null);");
            code.Line("continue;");
            code.Close();
            code.Line();
        }

        var sourceKey = "item." + key.SourceName;
        code.Open($"if ({(key.IsReference ? $"!({sourceKey} is null) && " : string.Empty)}existing.TryGetValue({sourceKey}, out var match))");
        code.Line($"existing.Remove({sourceKey});");
        if (call.Returns && add != "ordered")
        {
            code.Line($"var updated = {call.Method}(item, match{call.Create.Passed});");
            code.Open("if (!ReferenceEquals(updated, match))");
            code.Line("destination.Remove(match);");
            code.Line("destination.Add(updated);");
            code.Close();
        }
        else
        {
            code.Line(call.Update("item", "match"));
        }

        if (add == "ordered")
        {
            code.Line("ordered.Add(match);");
        }

        code.Close();
        code.Open("else");
        code.Line($"{add}.Add({call.Create.MapItem("item")});");
        code.Close();
        code.Close();
        code.Line();
        if (add == "ordered")
        {
            code.Line("destination.Clear();");
            code.Open("foreach (var item in ordered)");
            code.Line("destination.Add(item);");
            code.Close();
        }
        else
        {
            code.Open("foreach (var item in existing.Values)");
            code.Line("destination.Remove(item);");
            code.Close();
        }

        code.Close();
    }

    /// <summary>
    /// Matches items by position: each existing item is updated by the source item at its index, a null on either
    /// side is replaced, items past the destination's end are added and items past the source's end removed.
    /// </summary>
    private static void WriteByPosition(CodeWriter code, string name, MemberMap member, UpdateCall call)
    {
        var map = member.CheckItemNull ? $"item is null ? null : {call.Create.MapItem("item")}" : call.Create.MapItem("item");
        code.Open($"private static void {name}({member.SourceTypeName} source, {IList}<{member.DestinationItemName}> destination{call.Create.Parameters})");
        code.Line("var i = 0;");
        code.Open("foreach (var item in source)");
        code.Open("if (i < destination.Count)");
        code.Line("var existing = destination[i];");
        code.Open($"if ({(member.CheckItemNull ? "item is null || " : string.Empty)}existing is null)");
        code.Line($"destination[i] = {map};");
        code.Close();
        code.Open("else");
        code.Line(call.Returns ? $"destination[i] = {call.Method}(item, existing{call.Create.Passed});" : call.Update("item", "existing"));
        code.Close();
        code.Close();
        code.Open("else");
        code.Line($"destination.Add({map});");
        code.Close();
        code.Line();
        code.Line("i++;");
        code.Close();
        code.Line();
        code.Open("while (destination.Count > i)");
        code.Line("destination.RemoveAt(destination.Count - 1);");
        code.Close();
        code.Close();
    }
}
