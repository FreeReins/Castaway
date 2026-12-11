using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// Writes the statements that fill the <c>[MapFromParent]</c> properties of nested objects, once the object holding
/// them has its own values: <c>item.OrderId = result.Id;</c> for each item of <c>result.Lines</c>.
/// </summary>
internal static class ParentKeyWriter
{
    /// <summary>True when any of <paramref name="members"/>, or a part of an object unflattening rebuilds, has keys to fill.</summary>
    public static bool Any(IEnumerable<MemberMap> members)
    {
        foreach (var member in members)
        {
            if (member.ParentKeys.Count > 0 || Any(member.Parts))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The statements for <paramref name="members"/> of <paramref name="owner"/>, the variable or path that holds them.
    /// When it's <paramref name="updating"/> an existing object, a part that can't be set again may still be null.
    /// </summary>
    public static void Write(CodeWriter code, IEnumerable<MemberMap> members, string owner, bool updating)
    {
        foreach (var member in members)
        {
            if (member.ParentKeys.Count == 0 && !Any(member.Parts))
            {
                continue;
            }

            var target = owner + "." + member.DestinationName;
            var mayBeNull = member.CheckNull || member.NullGuards.Count > 0 || (updating && !member.CanUpdate && !member.IsStruct);
            if (mayBeNull)
            {
                code.Open($"if (!({target} is null))");
            }

            Write(code, member.Parts, target, updating);
            if (member.ParentKeys.Count > 0)
            {
                WriteKeys(code, member, owner, target);
            }

            if (mayBeNull)
            {
                code.Close();
            }
        }
    }

    private static void WriteKeys(CodeWriter code, MemberMap member, string owner, string target)
    {
        var isCollection = member.Kind == MemberKind.NestedCollection;
        if (isCollection)
        {
            code.Open($"foreach (var item in {target})");
            if (member.CheckItemNull)
            {
                code.Open("if (item is null)");
                code.Line("continue;");
                code.Close();
                code.Line();
            }
        }

        foreach (var key in member.ParentKeys)
        {
            code.Line($"{(isCollection ? "item" : target)}.{key.Child} = {owner}.{key.Parent};");
        }

        if (isCollection)
        {
            code.Close();
        }
    }
}
