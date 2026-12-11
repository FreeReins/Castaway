namespace Castaway.Emit;

/// <summary>How generated code calls the method that maps one value.</summary>
/// <param name="Method">The method.</param>
/// <param name="Arguments">What follows the value in the call, such as <c>, references</c>.</param>
/// <param name="Parameters">The same as parameters, for the helper that calls the method for each item.</param>
/// <param name="Passed">The arguments as that helper names them.</param>
internal sealed record MappingCall(string Method, string Arguments = "", string Parameters = "", string Passed = "")
{
    /// <summary>The call for one value, in a mapping method.</summary>
    public string Map(string value) => $"{Method}({value}{Arguments})";

    /// <summary>The same call with more at the end of each list.</summary>
    public MappingCall With(string arguments, string parameters, string passed) =>
        new(Method, Arguments + arguments, Parameters + parameters, Passed + passed);

    /// <summary>The call for one item, in a collection helper.</summary>
    public string MapItem(string item) => $"{Method}({item}{Passed})";
}
