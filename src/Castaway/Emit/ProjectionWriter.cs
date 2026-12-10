using System.Collections.Generic;
using Castaway.Model;
using Castaway.Parsing;

namespace Castaway.Emit;

/// <summary>
/// Writes <c>ProjectToB(this IQueryable&lt;A&gt;)</c>, which selects a <c>B</c> inside the query, so a database provider
/// such as Entity Framework Core reads only the columns <c>B</c> needs. The selector is an expression tree: nested
/// objects are created inline rather than by calling their methods, which a provider couldn't translate, and so are
/// the objects unflattening rebuilds. Collections become <c>Select</c> and <c>ToList</c>, and null checks use
/// <c>==</c>, since expression trees can't hold <c>?.</c> or <c>is</c>. [MapWith] converters are called as they are,
/// which Entity Framework runs on the rows it reads. Enums and built-in conversions convert inline
/// (<see cref="EnumHelpers"/>, <see cref="BuiltinHelpers"/>).
/// </summary>
internal sealed class ProjectionWriter
{
    private const string Enumerable = "global::System.Linq.Enumerable";

    private readonly MethodTable methods;
    private readonly EnumHelpers enums;
    private int count;

    public ProjectionWriter(MethodTable methods, EnumHelpers enums)
    {
        this.methods = methods;
        this.enums = enums;
    }

    /// <summary>
    /// Writes the method and its expression, or nothing when the mapping can't be one expression: a type that
    /// contains itself, directly or not, would be written inline forever.
    /// </summary>
    public void Write(CodeWriter code, PlannedMethod planned)
    {
        var path = new List<(string, string)> { planned.Keys };
        if (Create(planned.To, planned.Members, "source", 0, path) is not { } body)
        {
            return;
        }

        var (from, to) = (planned.From, planned.To);
        var field = "Projection" + ++count;
        code.Line();
        code.Line($"/// <summary>");
        code.Line($"/// Selects a <see cref=\"{to}\"/> from each item of <paramref name=\"source\"/> within the query, so a database reads");
        code.Line("/// only the columns it needs.");
        code.Line("/// </summary>");
        code.Open($"public static global::System.Linq.IQueryable<{to}> {planned.ProjectName}(this global::System.Linq.IQueryable<{from}> source)");
        code.Line($"return global::System.Linq.Queryable.Select(source, {field});");
        code.Close();
        code.Line();
        code.Line($"private static readonly global::System.Linq.Expressions.Expression<global::System.Func<{from}, {to}>> {field} =");
        foreach (var line in ("    source => " + Indent(body) + ";").Split('\n'))
        {
            code.Line(line);
        }
    }

    /// <summary>
    /// <c>new T(arguments) { assignments }</c> reading from <paramref name="root"/>, over several lines, or null when a
    /// member can't be written.
    /// </summary>
    private string? Create(string type, EquatableArray<MemberMap> members, string root, int depth, List<(string, string)> path)
    {
        var arguments = new List<string>();
        var assignments = new List<string>();
        foreach (var member in members)
        {
            if (Value(member, root, depth, path) is not { } value)
            {
                return null;
            }

            if (member.IsArgument)
            {
                arguments.Add(value);
            }
            else
            {
                assignments.Add($"{member.DestinationName} = {value},");
            }
        }

        var text = "new " + type;
        if (arguments.Count > 0)
        {
            text += "(\n    " + Indent(string.Join(",\n", arguments)) + ")";
        }
        else if (assignments.Count == 0)
        {
            return text + "()";
        }

        if (assignments.Count > 0)
        {
            text += "\n{\n    " + Indent(string.Join("\n", assignments)) + "\n}";
        }

        return text;
    }

    /// <summary>The expression that fills <paramref name="member"/>, reading from <paramref name="root"/>.</summary>
    private string? Value(MemberMap member, string root, int depth, List<(string, string)> path)
    {
        var read = root + "." + member.SourceName;
        var value = member.Kind switch
        {
            MemberKind.Direct => read,
            MemberKind.Converter => $"{member.Converter}({read})",
            MemberKind.CopyCollection => OrNull(member, read, Build(member, read)),
            MemberKind.Nested => Nested(member, read, depth, path),
            MemberKind.NestedCollection => NestedCollection(member, read, depth, path),
            MemberKind.Enum => enums.Project(member, read),
            MemberKind.EnumCollection => EnumCollection(member, read, depth),
            MemberKind.Builtin => BuiltinHelpers.Convert(member, read, "== null"),
            MemberKind.BuiltinCollection => BuiltinCollection(member, read, depth),
            MemberKind.Unflattened => Create(member.DestinationItemName!, member.Parts, root, depth, path),
            _ => null,
        };

        if (value is null || member.NullGuards.Count == 0)
        {
            return value;
        }

        var checks = new List<string>();
        foreach (var guard in member.NullGuards)
        {
            checks.Add($"{root}.{guard} == null");
        }

        var empty = member.GuardTypeName is null ? "null" : $"default({member.GuardTypeName})";
        return $"{string.Join(" || ", checks)} ? {empty} : {value}";
    }

    private string? Nested(MemberMap member, string read, int depth, List<(string, string)> path)
    {
        var created = Inline(member, read, depth, path);
        return created is null ? null : OrNull(member, read, created);
    }

    /// <summary>
    /// <c>Enumerable.ToList(Enumerable.Select(read, item1 =&gt; new T { ... }))</c>, or an array or set. The type
    /// arguments are written out, so nullable items infer no differently from the property.
    /// </summary>
    private string? NestedCollection(MemberMap member, string read, int depth, List<(string, string)> path)
    {
        var item = "item" + (depth + 1);
        var created = Inline(member, item, depth + 1, path);
        if (created is null)
        {
            return null;
        }

        var selector = member.CheckItemNull ? $"{item} == null ? null : {created}" : created;
        var select = $"{Enumerable}.Select<{member.SourceItemName}, {member.DestinationItemName}>({read}, {item} => {selector})";
        return OrNull(member, read, Build(member, select));
    }

    /// <summary><c>Enumerable.Select</c> with each item converted inline, so the provider can translate it.</summary>
    private string EnumCollection(MemberMap member, string read, int depth)
    {
        var item = "item" + (depth + 1);
        var converted = enums.Expression(member.Enum!, item);
        var select = $"{Enumerable}.Select<{member.SourceItemName}, {member.DestinationItemName}>({read}, {item} => {converted})";
        return OrNull(member, read, Build(member, select));
    }

    /// <summary><c>Enumerable.Select</c> with each item converted inline, as a single value is.</summary>
    private static string BuiltinCollection(MemberMap member, string read, int depth)
    {
        var item = "item" + (depth + 1);
        var select = $"{Enumerable}.Select<{member.SourceItemName}, {member.DestinationItemName}>({read}, {item} => {member.Builtin!.Apply(item)})";
        return OrNull(member, read, Build(member, select));
    }

    /// <summary>The nested type's creation, or null when it has no mapping or already contains this one.</summary>
    private string? Inline(MemberMap member, string root, int depth, List<(string, string)> path)
    {
        var keys = (member.SourceItemKey ?? string.Empty, member.DestinationItemKey ?? string.Empty);
        if (methods.Entry(keys.Item1, keys.Item2) is not { } entry || path.Contains(keys))
        {
            return null;
        }

        path.Add(keys);
        var created = Create(entry.Creates, entry.Members, root, depth, path);
        path.RemoveAt(path.Count - 1);
        return created;
    }

    /// <summary>The collection type the destination is built as, from <paramref name="items"/>.</summary>
    private static string Build(MemberMap member, string items) =>
        TypeFacts.BuildsArray(member.DestinationShape) ? $"{Enumerable}.ToArray<{member.DestinationItemName}>({items})"
        : TypeFacts.BuildsSet(member.DestinationShape) ? $"new {CollectionHelpers.BuiltType(member)}({items})"
        : $"{Enumerable}.ToList<{member.DestinationItemName}>({items})";

    private static string OrNull(MemberMap member, string read, string value) =>
        member.CheckNull ? $"{read} == null ? null : {value}" : value;

    /// <summary>Indents every line after the first by one level, for text placed inside another.</summary>
    private static string Indent(string text) => text.Replace("\n", "\n    ");
}
