namespace Castaway.Model;

/// <summary>A parameter a mapping method takes besides the source, for a property named in <c>Inputs</c>.</summary>
/// <param name="TypeName">Its type, as written in code.</param>
/// <param name="Name">Its name, as written in code.</param>
internal sealed record MethodInput(string TypeName, string Name);
