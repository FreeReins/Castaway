namespace Castaway.Model;

/// <summary>Everything needed to write one <c>&lt;Source&gt;Mapping</c> class. Holds no symbols or syntax.</summary>
internal sealed record MappingModel(
    string? Namespace,
    string ClassName,
    string HintName,
    bool IsPublic,
    string SourceShortName,
    EquatableArray<PairModel> Pairs,
    EquatableArray<DiagnosticInfo> Diagnostics)
{
    public string QualifiedClassName => "global::" + (Namespace is null ? string.Empty : Namespace + ".") + ClassName;
}
