using System.Collections.Generic;
using System.Linq;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>A <see cref="MappingModel"/> being read: the mappings of one source type whose class goes in one namespace.</summary>
internal sealed class MappingDraft
{
    private readonly INamedTypeSymbol source;

    public MappingDraft(INamedTypeSymbol source, string? ns)
    {
        this.source = source;
        Namespace = ns;
    }

    public string? Namespace { get; }

    /// <summary>True while every type mapped so far is public.</summary>
    public bool IsPublic { get; set; } = true;

    public List<PairModel> Pairs { get; } = new();

    public List<DiagnosticInfo> Diagnostics { get; } = new();

    public static string? NamespaceOf(INamedTypeSymbol type) =>
        type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString();

    public MappingModel ToModel(LocationInfo? location)
    {
        var chain = new List<string>();
        for (var current = source; current is not null; current = current.ContainingType)
        {
            chain.Insert(0, current.Name);
        }

        // Dots between containing types keep Outer.Inner and OuterInner apart, so two files never share a name.
        var own = NamespaceOf(source);
        var typeName = string.Join(".", chain);
        var fullName = own is null ? typeName : own + "." + typeName;
        var moved = Namespace != own;

        // A hyphen can't be in a name, so a file for a chosen namespace never shares its name with any other either.
        return new MappingModel(
            Namespace,
            string.Concat(chain) + "Mapping",
            (moved ? Namespace + "-" : string.Empty) + fullName + "Mapping.g.cs",
            IsPublic,
            source.Name,
            moved ? fullName : typeName,
            new EquatableArray<PairModel>([.. Pairs]),
            new EquatableArray<DiagnosticInfo>([.. Diagnostics.Distinct()]),
            location);
    }
}
