using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// One public method a mapping class would get. The emitter writes these and the checks report on them, so both
/// make the same decisions.
/// </summary>
/// <param name="Pair">The <c>[MapsTo]</c> it comes from.</param>
/// <param name="Name">The method's name.</param>
/// <param name="From">The parameter type, as written in code.</param>
/// <param name="To">The return type, as written in code.</param>
/// <param name="Members">The properties it fills.</param>
/// <param name="IsDuplicate">True when an earlier method has the same name and parameter, so this one is left out (CAST010).</param>
internal sealed record PlannedMethod(PairModel Pair, string Name, string From, string To, EquatableArray<MemberMap> Members, bool IsDuplicate)
{
    /// <summary>
    /// The method that maps a whole collection. It takes <c>IEnumerable&lt;From&gt;</c>, so it clashes with another
    /// only when this method does, and <see cref="IsDuplicate"/> covers both.
    /// </summary>
    public string ListName => Name + "List";

    /// <summary>The method that projects an <c>IQueryable</c>, such as <c>ProjectToProduct</c>.</summary>
    public string ProjectName => "Project" + Name;

    /// <summary>The types it maps between, as <see cref="MethodEntry"/> keys them.</summary>
    public (string Source, string Destination) Keys =>
        From == Pair.SourceName ? (Pair.SourceKey, Pair.TargetKey) : (Pair.TargetKey, Pair.SourceKey);

    /// <summary>
    /// The members an existing object can take, for the overload that updates one. It's written only when there's at
    /// least one, so a struct (which would be updated as a copy) or a record of <c>init</c> properties gets none.
    /// </summary>
    public List<MemberMap> UpdateMembers
    {
        get
        {
            var result = new List<MemberMap>();
            foreach (var member in Members)
            {
                if (member.CanUpdate)
                {
                    result.Add(member);
                }
            }

            return result;
        }
    }

    /// <summary>True when a method filling <paramref name="members"/> gets an overload that updates an existing object.</summary>
    public static bool Updates(EquatableArray<MemberMap> members)
    {
        foreach (var member in members)
        {
            if (member.CanUpdate)
            {
                return true;
            }
        }

        return false;
    }

    public static List<PlannedMethod> For(MappingModel model, GeneratorOptions options)
    {
        var signatures = new HashSet<(string Name, string Parameter)>();
        var result = new List<PlannedMethod>();
        foreach (var pair in model.Pairs)
        {
            if (pair.EmitTo)
            {
                Add(result, signatures, pair, MethodTable.ToName(pair, options), pair.SourceName, pair.TargetName, pair.ToMembers);
            }

            if (pair.EmitFrom)
            {
                Add(result, signatures, pair, MethodTable.FromName(pair, options), pair.TargetName, pair.SourceName, pair.FromMembers);
            }
        }

        return result;
    }

    private static void Add(
        List<PlannedMethod> result,
        HashSet<(string Name, string Parameter)> signatures,
        PairModel pair,
        string name,
        string from,
        string to,
        EquatableArray<MemberMap> members) =>
        result.Add(new PlannedMethod(pair, name, from, to, members, !signatures.Add((name, from))));
}
