using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// Writes the mappings with <c>PreserveReferences</c>, which map each source object once per call. Every mapping one
/// of them reaches gets a private method here that takes the call's <c>References</c>: what it has mapped so far, by
/// source object. A new object is remembered before its settable properties are filled, so objects that refer to
/// each other find it there.
/// </summary>
internal sealed class SharedWriter : IMappingCalls
{
    private readonly List<(MethodEntry Entry, bool Updates)> pending = new();
    private readonly HashSet<int> guarded = new();
    private readonly CodeWriter code;
    private readonly MethodTable methods;
    private readonly BodyWriter bodies;
    private readonly bool useNullableSyntax;

    public SharedWriter(
        CodeWriter code,
        MethodTable methods,
        CollectionHelpers helpers,
        EnumHelpers enums,
        BuiltinHelpers builtins,
        UpdateWriter updates,
        bool useNullableSyntax)
    {
        this.code = code;
        this.methods = methods;
        this.useNullableSyntax = useNullableSyntax;
        bodies = new BodyWriter(code, new ValueWriter(this, helpers, enums, builtins), updates, this, useNullableSyntax);
    }

    /// <summary>The call a public method makes, which starts with nothing mapped.</summary>
    public MappingCall StartFor(MethodEntry entry) =>
        InputText.Call("MapShared" + Number(entry, updates: false), entry.Inputs).With(", new References()", ", References references", ", references");

    /// <summary>The name of the method that updates an existing object with <paramref name="entry"/>.</summary>
    public string UpdateFor(MethodEntry entry) => "UpdateShared" + Number(entry, updates: true);

    public MappingCall? Find(MemberMap member) => methods.Entry(member) is { } entry ? CallFor(entry) : null;

    public UpdateCall? FindUpdate(MemberMap member) =>
        methods.Entry(member) is { Updates: true } entry ? new UpdateCall(CallFor(entry), UpdateFor(entry), Returns: true, entry.Key) : null;

    /// <summary>Writes every method asked for, the ones those ask for in turn, and the class that holds what's mapped.</summary>
    public void WriteAll()
    {
        // Writing a method can ask for another, or for the update of an earlier one, so updates come in a later pass.
        var created = 0;
        var updated = new HashSet<int>();
        for (var found = true; found;)
        {
            found = false;
            for (; created < pending.Count; created++)
            {
                WriteCreate(pending[created].Entry, created + 1);
            }

            for (var i = 0; i < pending.Count; i++)
            {
                if (pending[i].Updates && updated.Add(i))
                {
                    WriteUpdate(pending[i].Entry, i + 1);
                    found = true;
                }
            }
        }

        if (pending.Count > 0)
        {
            WriteReferences();
        }
    }

    private static MappingCall Call(int number) =>
        new("MapShared" + number, ", references", ", References references", ", references");

    private MappingCall CallFor(MethodEntry entry) => Call(Number(entry, updates: false));

    private int Number(MethodEntry entry, bool updates)
    {
        var index = pending.FindIndex(p => p.Entry.Method == entry.Method && p.Entry.SourceKey == entry.SourceKey);
        if (index < 0)
        {
            index = pending.Count;
            pending.Add((entry, updates));
        }
        else if (updates)
        {
            pending[index] = (pending[index].Entry, true);
        }

        return index + 1;
    }

    /// <summary>
    /// Creates the object with what only its creation can set, remembers it, then sets the rest. A struct can't be
    /// shared, so a mapping from or to one just creates it.
    /// </summary>
    private void WriteCreate(MethodEntry entry, int number)
    {
        code.Line();
        code.Open($"private static {entry.Creates} MapShared{number}({entry.Reads} source{InputText.Parameters(entry.Inputs)}, References references)");
        if (!entry.AreClasses)
        {
            bodies.WriteCreate(entry.Creates, entry.Members);
            code.Close();
            return;
        }

        WriteLookup(number);
        var first = new List<MemberMap>();
        var later = new List<MemberMap>();
        foreach (var member in entry.Members)
        {
            (member.IsArgument || member.IsRequired || !member.CanUpdate ? first : later).Add(member);
        }

        if (Reaches(first, entry, new HashSet<string>()) && guarded.Add(number))
        {
            code.Open($"if (!references.Creating{number}.Add(source))");
            code.Line($"throw new global::System.InvalidOperationException(\"{Cycle(entry)}\");");
            code.Close();
            code.Line();
        }

        if (first.Count == 0)
        {
            code.Line($"var result = new {entry.Creates}();");
        }
        else
        {
            bodies.WriteNew("var result =", entry.Creates, first);
        }

        code.Line($"references.Mapped{number}.Add(source, result);");
        bodies.WriteAssignments(later, "result");
        ParentKeyWriter.Write(code, entry.Members, "result", updating: false);
        code.Line("return result;");
        code.Close();
    }

    /// <summary>
    /// Updates an object that already exists and returns it, unless the source is mapped already, or another source
    /// took the object: then the two are different now, and this one gets a new object.
    /// </summary>
    private void WriteUpdate(MethodEntry entry, int number)
    {
        code.Line();
        code.Open($"private static {entry.Creates} UpdateShared{number}({entry.Reads} source, {entry.Creates} destination{InputText.Parameters(entry.Inputs)}, References references)");
        if (entry.AreClasses)
        {
            WriteLookup(number);
        }

        code.Open("if (!references.Updated.Add(destination))");
        code.Line($"return MapShared{number}(source{InputText.Arguments(entry.Inputs)}, references);");
        code.Close();
        code.Line();
        if (entry.AreClasses)
        {
            code.Line($"references.Mapped{number}.Add(source, destination);");
        }

        var members = PlannedMethod.Updatable(entry.Members);
        bodies.WriteUpdates(members, "destination");
        ParentKeyWriter.Write(code, members, "destination", updating: true);
        code.Line("return destination;");
        code.Close();
    }

    private void WriteLookup(int number)
    {
        code.Open($"if (references.Mapped{number}.TryGetValue(source, out var mapped))");
        code.Line("return mapped;");
        code.Close();
        code.Line();
    }

    /// <summary>True when creating <paramref name="members"/> can map another object of the same two types as <paramref name="target"/>.</summary>
    private bool Reaches(IEnumerable<MemberMap> members, MethodEntry target, HashSet<string> seen)
    {
        foreach (var member in members)
        {
            if (Reaches(member.Parts, target, seen))
            {
                return true;
            }

            if (MethodTable.NeedsMethod(member) && methods.Entry(member) is { } entry && seen.Add(entry.SourceKey + "|" + entry.DestinationKey)
                && ((entry.SourceKey == target.SourceKey && entry.DestinationKey == target.DestinationKey) || Reaches(entry.Members, target, seen)))
            {
                return true;
            }
        }

        return false;
    }

    private static string Cycle(MethodEntry entry)
    {
        var (source, destination) = (entry.Reads.Replace("global::", string.Empty), entry.Creates.Replace("global::", string.Empty));
        return $"A {source} refers back to itself through a value {destination} needs while it's created: a constructor parameter, "
            + "or an init or required property. Give that property a set accessor, so it can be filled afterwards.";
    }

    private void WriteReferences()
    {
        const string collections = "global::System.Collections.Generic";
        var nullable = useNullableSyntax ? "?" : string.Empty;
        code.Line();
        code.Line("/// <summary>What one call has mapped so far, by source object, so each is mapped once.</summary>");
        code.Open("private sealed class References");
        code.Line($"public readonly {collections}.HashSet<object> Updated = new {collections}.HashSet<object>(ByReference.Instance);");
        for (var i = 0; i < pending.Count; i++)
        {
            var entry = pending[i].Entry;
            if (entry.AreClasses)
            {
                var type = $"{collections}.Dictionary<object, {entry.Creates}>";
                code.Line($"public readonly {type} Mapped{i + 1} = new {type}(ByReference.Instance);");
                if (guarded.Contains(i + 1))
                {
                    code.Line($"public readonly {collections}.HashSet<object> Creating{i + 1} = new {collections}.HashSet<object>(ByReference.Instance);");
                }
            }
        }

        code.Close();
        code.Line();
        code.Line("/// <summary>Compares objects by reference, whatever their own <c>Equals</c> says.</summary>");
        code.Open($"private sealed class ByReference : {collections}.IEqualityComparer<object>");
        code.Line("public static readonly ByReference Instance = new ByReference();");
        code.Line();
        code.Open($"bool {collections}.IEqualityComparer<object>.Equals(object{nullable} x, object{nullable} y)");
        code.Line("return ReferenceEquals(x, y);");
        code.Close();
        code.Line();
        code.Open($"int {collections}.IEqualityComparer<object>.GetHashCode(object value)");
        code.Line("return global::System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);");
        code.Close();
        code.Close();
    }
}
