namespace Castaway;

/// <summary>Names of the pipeline steps, so tests can check that they're cached.</summary>
internal static class TrackingNames
{
    public const string Mappings = nameof(Mappings);
    public const string EmitModels = nameof(EmitModels);
    public const string MethodTable = nameof(MethodTable);
    public const string ClassNames = nameof(ClassNames);
    public const string Options = nameof(Options);
    public const string Inputs = nameof(Inputs);
    public const string Checks = nameof(Checks);
}
