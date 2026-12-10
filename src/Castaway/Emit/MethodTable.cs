using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// Generated mapping methods, found by their source and destination types. Nested properties call these.
/// </summary>
internal sealed class MethodTable
{
    private readonly Dictionary<(string Source, string Destination), MethodEntry> methods = new();

    /// <summary>Builds the table. A later entry for the same two types replaces an earlier one.</summary>
    public MethodTable(EquatableArray<MethodEntry> entries)
    {
        foreach (var entry in entries)
        {
            methods[(entry.SourceKey, entry.DestinationKey)] = entry;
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
                var method = mapping.QualifiedClassName + "." + ToName(pair, options);
                entries.Add(new MethodEntry(
                    pair.SourceKey, pair.TargetKey, method, PlannedMethod.Updates(pair.ToMembers), pair.ToKey, pair.TargetName, pair.ToMembers));
            }

            if (pair.EmitFrom)
            {
                var method = mapping.QualifiedClassName + "." + FromName(pair, options);
                entries.Add(new MethodEntry(
                    pair.TargetKey, pair.SourceKey, method, PlannedMethod.Updates(pair.FromMembers), pair.FromKey, pair.SourceName, pair.FromMembers));
            }
        }

        return new EquatableArray<MethodEntry>([.. entries]);
    }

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

    public string? Find(string? source, string? destination) => Entry(source, destination)?.Method;

    public MethodEntry? Entry(string? source, string? destination) =>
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
