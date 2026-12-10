namespace Castaway.Model;

/// <summary>
/// What one class or file with <c>[MapsTo]</c> gives: a class gives at most one mapping, and a file with
/// <c>[assembly: MapsTo]</c> one for each type it's the first to map. <paramref name="Diagnostics"/> holds the
/// problems that belong to no mapping, such as an assembly attribute that names one type.
/// </summary>
internal sealed record ParseResult(EquatableArray<MappingModel> Models, EquatableArray<DiagnosticInfo> Diagnostics)
{
    public static ParseResult Of(MappingModel? model) =>
        new(model is null ? EquatableArray<MappingModel>.Empty : new EquatableArray<MappingModel>([model]), EquatableArray<DiagnosticInfo>.Empty);
}
