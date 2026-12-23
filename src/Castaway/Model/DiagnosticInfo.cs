using Microsoft.CodeAnalysis;

namespace Castaway.Model;

/// <summary>A diagnostic held as plain values until the output step reports it.</summary>
internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, LocationInfo? Location, EquatableArray<string> Arguments)
{
    /// <summary>What a quick fix needs to know beyond the location, or null when the location is enough.</summary>
    public FixHint? Fix { get; init; }

    public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, LocationInfo? location, params string[] arguments) =>
        new(descriptor, location, new EquatableArray<string>(arguments));

    public Diagnostic ToDiagnostic() =>
        Diagnostic.Create(Descriptor, Location?.ToLocation(), Fix?.ToProperties(), [.. Arguments]);
}
