using System.Linq;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>Writes a method's inputs, each after a comma, since they always follow the source.</summary>
internal static class InputText
{
    /// <summary><c>, string userName</c>, in a method's signature.</summary>
    public static string Parameters(EquatableArray<MethodInput> inputs) =>
        string.Concat(inputs.Select(i => $", {i.TypeName} {i.Name}"));

    /// <summary><c>, userName</c>, where a method passes its own on.</summary>
    public static string Arguments(EquatableArray<MethodInput> inputs) => string.Concat(inputs.Select(i => ", " + i.Name));

    /// <summary>
    /// The call to <paramref name="method"/> from a method with the same inputs. A
    /// collection helper names them <c>input1</c> and so on, apart from its own variables.
    /// </summary>
    public static MappingCall Call(string method, EquatableArray<MethodInput> inputs) => new(
        method,
        Arguments(inputs),
        string.Concat(inputs.Select((input, i) => $", {input.TypeName} input{i + 1}")),
        string.Concat(inputs.Select((_, i) => $", input{i + 1}")));
}
