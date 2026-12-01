using Castaway.Emit;

namespace Castaway.Model;

/// <summary>
/// Everything one generated file depends on. <paramref name="Methods"/> holds only the methods this mapping calls, so
/// an edit to another mapping leaves this input equal and the file isn't written again.
/// </summary>
/// <param name="Model">The mapping.</param>
/// <param name="Methods">The other mappings' methods that this one calls.</param>
/// <param name="Options">Settings for the whole compilation.</param>
/// <param name="ClashesWith">The type that already got this mapping's class name, or null.</param>
internal sealed record EmitInput(MappingModel Model, EquatableArray<MethodEntry> Methods, GeneratorOptions Options, string? ClashesWith)
{
    public static EmitInput Create(MappingModel model, EquatableArray<MethodEntry> methods, EquatableArray<GeneratedName> names, GeneratorOptions options) =>
        new(model, MethodTable.Slice(model, methods), options, EarlierClash(model, names));

    /// <summary>The first type, before this one, whose mapping class has the same name.</summary>
    private static string? EarlierClash(MappingModel model, EquatableArray<GeneratedName> names)
    {
        var className = model.QualifiedClassName;
        foreach (var name in names)
        {
            if (name.HintName == model.HintName)
            {
                return null;
            }

            if (name.ClassName == className)
            {
                return name.TypeName;
            }
        }

        return null;
    }
}
