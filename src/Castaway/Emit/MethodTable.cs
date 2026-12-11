using System.Collections.Generic;
using System.Linq;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// Generated mapping methods, found by their source and destination types. Nested properties call these.
/// </summary>
internal sealed class MethodTable
{
    private readonly Dictionary<(string Source, string Destination), MethodEntry> methods = new();

    /// <summary>
    /// Builds the table. A later entry for the same two types replaces an earlier one, except that one with inputs,
    /// which nested properties can't call, never replaces one without.
    /// </summary>
    public MethodTable(EquatableArray<MethodEntry> entries)
    {
        foreach (var entry in entries)
        {
            var key = (entry.SourceKey, entry.DestinationKey);
            if (entry.Inputs.Count == 0 || !methods.TryGetValue(key, out var earlier) || earlier.Inputs.Count > 0)
            {
                methods[key] = entry;
            }
        }
    }

    public static string ToName(PairModel pair, GeneratorOptions options) => pair.ToMethod ?? options.ToMethod ?? "To" + pair.TargetShortName;

    public static string FromName(PairModel pair, GeneratorOptions options) => pair.FromMethod ?? options.FromMethod ?? "To" + pair.SourceShortName;

    /// <summary>The methods one mapping makes, for other mappings to call.</summary>
    public static EquatableArray<MethodEntry> Entries(MappingModel mapping, GeneratorOptions options)
    {
        var entries = new List<MethodEntry>();
        foreach (var pair in mapping.Pairs)
        {
            if (pair.EmitTo)
            {
                entries.Add(ToEntry(mapping, pair, options));
            }

            if (pair.EmitFrom)
            {
                entries.Add(FromEntry(mapping, pair, options));
            }
        }

        return new EquatableArray<MethodEntry>([.. entries]);
    }

    /// <summary>The method that maps the pair's source to its target.</summary>
    public static MethodEntry ToEntry(MappingModel mapping, PairModel pair, GeneratorOptions options) => new(
        pair.SourceKey,
        pair.TargetKey,
        mapping.QualifiedClassName + "." + ToName(pair, options),
        PlannedMethod.Updates(pair.ToMembers),
        pair.ToKey,
        pair.SourceName,
        pair.TargetName,
        pair.AreClasses,
        pair.ToInputs,
        pair.ToMembers);

    /// <summary>The method that maps the pair's target back to its source.</summary>
    public static MethodEntry FromEntry(MappingModel mapping, PairModel pair, GeneratorOptions options) => new(
        pair.TargetKey,
        pair.SourceKey,
        mapping.QualifiedClassName + "." + FromName(pair, options),
        PlannedMethod.Updates(pair.FromMembers),
        pair.FromKey,
        pair.TargetName,
        pair.SourceName,
        pair.AreClasses,
        pair.FromInputs,
        pair.FromMembers);

    /// <summary>Every mapping's methods, in one list.</summary>
    public static EquatableArray<MethodEntry> Join(IEnumerable<EquatableArray<MethodEntry>> parts)
    {
        var all = new List<MethodEntry>();
        foreach (var part in parts)
        {
            all.AddRange(part);
        }

        return new EquatableArray<MethodEntry>([.. all]);
    }

    /// <summary>
    /// The entries of <paramref name="all"/> that <paramref name="mapping"/> looks up, in their order: the methods it
    /// calls, and the ones those call in turn, which its projections write inline.
    /// </summary>
    public static EquatableArray<MethodEntry> Slice(MappingModel mapping, EquatableArray<MethodEntry> all)
    {
        var wanted = new HashSet<(string?, string?)>();
        foreach (var pair in mapping.Pairs)
        {
            AddWanted(wanted, pair.ToMembers);
            AddWanted(wanted, pair.FromMembers);
        }

        // Each pass adds what the entries found so far call, until nothing new turns up.
        var count = -1;
        while (count != wanted.Count)
        {
            count = wanted.Count;
            foreach (var entry in all)
            {
                if (wanted.Contains((entry.SourceKey, entry.DestinationKey)))
                {
                    AddWanted(wanted, entry.Members);
                }
            }
        }

        var slice = new List<MethodEntry>();
        foreach (var entry in all)
        {
            if (wanted.Contains((entry.SourceKey, entry.DestinationKey)))
            {
                slice.Add(entry);
            }
        }

        return new EquatableArray<MethodEntry>([.. slice]);
    }

    /// <summary>True for members filled by calling another mapping's method.</summary>
    public static bool NeedsMethod(MemberMap member) => member.Kind is MemberKind.Nested or MemberKind.NestedCollection;

    /// <summary>
    /// The method that maps the member's value, or one item of it. One that takes inputs isn't found, since a nested
    /// mapping has none to give.
    /// </summary>
    public MethodEntry? Entry(MemberMap member) =>
        Entry(member.SourceItemKey, member.DestinationItemKey) is { Inputs.Count: 0 } entry ? entry : null;

    /// <summary>The inputs of the only method that could map the member, for messages, or null.</summary>
    public string? MissingInputs(MemberMap member) =>
        Entry(member.SourceItemKey, member.DestinationItemKey) is { Inputs.Count: > 0 } entry
            ? string.Join(", ", entry.Inputs.Select(i => i.Name))
            : null;

    private MethodEntry? Entry(string? source, string? destination) =>
        source is not null && destination is not null && methods.TryGetValue((source, destination), out var entry) ? entry : null;

    private static void AddWanted(HashSet<(string?, string?)> wanted, EquatableArray<MemberMap> members)
    {
        foreach (var member in members)
        {
            if (NeedsMethod(member))
            {
                wanted.Add((member.SourceItemKey, member.DestinationItemKey));
            }

            AddWanted(wanted, member.Parts);
        }
    }
}
