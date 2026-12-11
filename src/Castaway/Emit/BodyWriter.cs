using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>Writes the statements inside mapping methods: creating an object, and setting properties of an existing one.</summary>
internal sealed class BodyWriter
{
    private readonly CodeWriter code;
    private readonly ValueWriter values;
    private readonly UpdateWriter updates;
    private readonly IMappingCalls calls;
    private readonly string missing;

    public BodyWriter(CodeWriter code, ValueWriter values, UpdateWriter updates, IMappingCalls calls, bool useNullableSyntax)
    {
        this.code = code;
        this.values = values;
        this.updates = updates;
        this.calls = calls;
        missing = useNullableSyntax ? "default!" : "default";
    }

    /// <summary>Creates a <paramref name="type"/>, filled with <paramref name="members"/>, and returns it.</summary>
    public void WriteCreate(string type, EquatableArray<MemberMap> members)
    {
        if (ParentKeyWriter.Any(members))
        {
            WriteNew("var result =", type, members);
            ParentKeyWriter.Write(code, members, "result", updating: false);
            code.Line("return result;");
        }
        else
        {
            WriteNew("return", type, members);
        }
    }

    /// <summary><c>new T(arguments) { assignments }</c> after <paramref name="start"/>, filled with <paramref name="members"/>.</summary>
    public void WriteNew(string start, string type, IEnumerable<MemberMap> members)
    {
        var arguments = new List<string>();
        var assignments = new List<string>();
        foreach (var member in members)
        {
            var value = values.Value(member);
            if (member.IsArgument)
            {
                arguments.Add(value ?? missing);
            }
            else if (value is not null)
            {
                assignments.Add($"{member.DestinationName} = {value},");
            }
            else if (member.IsRequired)
            {
                assignments.Add($"{member.DestinationName} = {missing},");
            }
        }

        WriteCreation(start, type, arguments, assignments);
    }

    /// <summary>Sets <paramref name="members"/> on <paramref name="owner"/>, an object just created, so nothing in it is kept.</summary>
    public void WriteAssignments(IEnumerable<MemberMap> members, string owner)
    {
        foreach (var member in members)
        {
            if (values.Value(member) is { } value)
            {
                Lines($"{owner}.{member.DestinationName} = {value};");
            }
        }
    }

    /// <summary>The statements that set <paramref name="members"/> on <paramref name="owner"/>.</summary>
    public void WriteUpdates(IEnumerable<MemberMap> members, string owner)
    {
        foreach (var member in members)
        {
            if (member.Kind == MemberKind.Unflattened)
            {
                WriteUnflattenedUpdate(member, owner);
            }
            else if (!updates.TryWrite(code, member, owner, calls) && values.Value(member) is { } value)
            {
                code.Line($"{owner}.{member.DestinationName} = {value};");
            }
        }
    }

    /// <summary>
    /// Sets the properties of an object unflattening rebuilds on the one <paramref name="owner"/> already holds, so an
    /// entity keeps the values the flattened type doesn't carry. It's created when it's null, and replaced when none
    /// of its properties can be set in place: a struct, or a class of <c>init</c> properties.
    /// </summary>
    private void WriteUnflattenedUpdate(MemberMap member, string owner)
    {
        var target = owner + "." + member.DestinationName;
        var inPlace = new List<MemberMap>();
        foreach (var part in member.Parts)
        {
            if (part.CanUpdate)
            {
                inPlace.Add(part);
            }
        }

        if (inPlace.Count == 0)
        {
            Lines($"{target} = {values.Unflattened(member)};");
            return;
        }

        code.Open($"if ({target} is null)");
        Lines($"{target} = {values.Unflattened(member)};");
        code.Close();
        code.Open("else");
        WriteUpdates(inPlace, target);
        code.Close();
    }

    /// <summary>
    /// <c>return new T(arguments) { assignments };</c>, or another <paramref name="start"/>, one argument or assignment per line. The braces are left
    /// out when the constructor sets everything.
    /// </summary>
    private void WriteCreation(string start, string type, List<string> arguments, List<string> assignments)
    {
        var hasInitializer = arguments.Count == 0 || assignments.Count > 0;
        if (arguments.Count == 0)
        {
            code.Line($"{start} new {type}");
        }
        else
        {
            code.Line($"{start} new {type}(");
            for (var i = 0; i < arguments.Count; i++)
            {
                var end = i < arguments.Count - 1 ? "," : hasInitializer ? ")" : ");";
                Lines($"    {Indent(arguments[i])}{end}");
            }
        }

        if (hasInitializer)
        {
            code.Line("{");
            foreach (var assignment in assignments)
            {
                Lines("    " + Indent(assignment));
            }

            code.Line("};");
        }
    }

    /// <summary>Writes <paramref name="text"/> line by line, so a value over several lines keeps its indentation.</summary>
    private void Lines(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            code.Line(line);
        }
    }

    /// <summary>Indents every line after the first by one level, for text placed inside another.</summary>
    private static string Indent(string text) => text.Replace("\n", "\n    ");
}
