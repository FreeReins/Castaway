using Castaway.Model;

namespace Castaway.Emit;

/// <summary>Finds the methods that map a member's nested objects.</summary>
internal interface IMappingCalls
{
    /// <summary>The call that maps the member's value, or one item of it, or null when there's no mapping (CAST005).</summary>
    MappingCall? Find(MemberMap member);

    /// <summary>The call that updates an existing object in place, or null when the mapping has none.</summary>
    UpdateCall? FindUpdate(MemberMap member);
}
