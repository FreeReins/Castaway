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
/// <param name="Entry">The method as other mappings find it.</param>
/// <param name="IsPublic">True when the method is public, false when it's internal.</param>
/// <param name="IsDuplicate">True when an earlier method has the same name and parameter, so this one is left out (CAST010).</param>
internal sealed record PlannedMethod(PairModel Pair, string Name, string From, string To, EquatableArray<MemberMap> Members, MethodEntry Entry, bool IsPublic, bool IsDuplicate)
{
    /// <summary>
    /// The method that maps a whole collection. It takes <c>IEnumerable&lt;From&gt;</c>, so it clashes with another
    /// only when this method does, and <see cref="IsDuplicate"/> covers both.
    /// </summary>
    public string ListName => Name + "List";

    /// <summary>The method that projects an <c>IQueryable</c>, such as <c>ProjectToProduct</c>.</summary>
    public string ProjectName => "Project" + Name;

    /// <summary>The types it maps between, as <see cref="MethodEntry"/> keys them.</summary>
    public (string Source, string Destination) Keys => (Entry.SourceKey, Entry.DestinationKey);

    /// <summary>
    /// The members an existing object can take, for the overload that updates one. It's written only when there's at
    /// least one, so a struct (which would be updated as a copy) or a record of <c>init</c> properties gets none.
    /// </summary>
    public List<MemberMap> UpdateMembers => Updatable(Members);

    /// <summary>The <paramref name="members"/> that can be set on an object that already exists.</summary>
    public static List<MemberMap> Updatable(EquatableArray<MemberMap> members)
    {
        var result = new List<MemberMap>();
        foreach (var member in members)
        {
            if (member.CanUpdate)
            {
                result.Add(member);
            }
        }

        return result;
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
            var isPublic = CanCallFromOutside(model, pair, options);
            if (pair.EmitTo)
            {
                Add(result, signatures, pair, MethodTable.ToName(pair, options), MethodTable.ToEntry(model, pair, options), isPublic);
            }

            if (pair.EmitFrom)
            {
                Add(result, signatures, pair, MethodTable.FromName(pair, options), MethodTable.FromEntry(model, pair, options), isPublic);
            }
        }

        return result;
    }

    /// <summary>The mapping's own setting, or else the assembly's, or else whether every type the class maps, or the method takes, is public.</summary>
    private static bool CanCallFromOutside(MappingModel model, PairModel pair, GeneratorOptions options) =>
        (pair.Access == MethodAccess.Default ? options.Access : pair.Access) switch
        {
            MethodAccess.Internal => false,
            MethodAccess.Public => pair.TypesArePublic,
            _ => model.TypesArePublic && pair.TypesArePublic,
        };

    private static void Add(
        List<PlannedMethod> result,
        HashSet<(string Name, string Parameter)> signatures,
        PairModel pair,
        string name,
        MethodEntry entry,
        bool isPublic) =>
        result.Add(new PlannedMethod(pair, name, entry.Reads, entry.Creates, entry.Members, entry, isPublic, !signatures.Add((name, entry.Reads))));
}
