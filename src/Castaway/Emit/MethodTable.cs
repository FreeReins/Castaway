using System.Collections.Generic;
using Castaway.Model;

namespace Castaway.Emit;

/// <summary>
/// Every generated mapping method in the compilation, found by its source and destination types. Nested properties
/// call these.
/// </summary>
internal sealed class MethodTable
{
    private readonly Dictionary<(string Source, string Destination), string> methods = new();

    public MethodTable(EquatableArray<MappingModel> mappings, GeneratorOptions options)
    {
        foreach (var mapping in mappings)
        {
            foreach (var pair in mapping.Pairs)
            {
                if (pair.EmitTo)
                {
                    methods[(pair.SourceKey, pair.TargetKey)] = mapping.QualifiedClassName + "." + ToName(pair, options);
                }

                if (pair.EmitFrom)
                {
                    methods[(pair.TargetKey, pair.SourceKey)] = mapping.QualifiedClassName + "." + FromName(pair, options);
                }
            }
        }
    }

    public static string ToName(PairModel pair, GeneratorOptions options) => pair.ToMethod ?? options.ToMethod ?? "To" + pair.TargetShortName;

    public static string FromName(PairModel pair, GeneratorOptions options) => pair.FromMethod ?? options.FromMethod ?? "To" + pair.SourceShortName;

    public string? Find(string? source, string? destination) =>
        source is not null && destination is not null && methods.TryGetValue((source, destination), out var method) ? method : null;
}
