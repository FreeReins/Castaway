using Castaway.Model;

namespace Castaway.Emit;

/// <summary>How generated code updates an object that already exists.</summary>
/// <param name="Create">The call that maps to a new object, for when there's none to update.</param>
/// <param name="Method">The update method.</param>
/// <param name="Returns">
/// True when the method returns the object to use, which can be another than the one given: with
/// <c>PreserveReferences</c>, the source may be mapped already.
/// </param>
/// <param name="Key">The property that matches a collection's items, or null when there's none.</param>
internal sealed record UpdateCall(MappingCall Create, string Method, bool Returns, ItemKey? Key)
{
    /// <summary>The statement that updates <paramref name="target"/>, a variable or property, from <paramref name="value"/>.</summary>
    public string Update(string value, string target) =>
        $"{(Returns ? target + " = " : string.Empty)}{Method}({value}, {target}{Create.Arguments});";
}
