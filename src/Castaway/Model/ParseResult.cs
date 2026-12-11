using System.Collections.Generic;

namespace Castaway.Model;

/// <summary>
/// What one class or file with <c>[MapsTo]</c> gives: a class gives one mapping per namespace its methods go in, and a
/// file with <c>[assembly: MapsTo]</c> the same for each type it's the first to map. <paramref name="Diagnostics"/> holds the
/// problems that belong to no mapping, such as an assembly attribute that names one type.
/// </summary>
internal sealed record ParseResult(EquatableArray<MappingModel> Models, EquatableArray<DiagnosticInfo> Diagnostics)
{
    public static ParseResult Of(List<MappingModel> models) =>
        new(new EquatableArray<MappingModel>([.. models]), EquatableArray<DiagnosticInfo>.Empty);
}
