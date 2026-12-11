using Castaway.Model;

namespace Castaway.Emit;

/// <summary>Maps nested objects with the public methods of their own mapping classes.</summary>
internal sealed class DirectCalls : IMappingCalls
{
    private readonly MethodTable methods;

    public DirectCalls(MethodTable methods) => this.methods = methods;

    public MappingCall? Find(MemberMap member) => methods.Entry(member) is { } entry ? new MappingCall(entry.Method) : null;

    public UpdateCall? FindUpdate(MemberMap member) =>
        methods.Entry(member) is { Updates: true } entry ? new UpdateCall(new MappingCall(entry.Method), entry.Method, Returns: false, entry.Key) : null;
}
