namespace Castaway.Model;

/// <summary>Settings that come from the compilation rather than from one type.</summary>
/// <param name="ToMethod">The assembly-wide default name for the source-to-target method.</param>
/// <param name="FromMethod">The assembly-wide default name for the target-to-source method.</param>
/// <param name="Access">Who can call the methods of a mapping that doesn't say.</param>
/// <param name="UseCollectionsMarshal">True when the target framework has <c>CollectionsMarshal.SetCount</c> (.NET 8+).</param>
/// <param name="UseNullableSyntax">True when the language version is C# 8 or later, so <c>#nullable</c> is allowed.</param>
/// <param name="UseSetCapacity">True when sets can be created at their final size.</param>
/// <param name="UseNonEnumeratedCount">True when <c>Enumerable.TryGetNonEnumeratedCount</c> can size results.</param>
internal sealed record GeneratorOptions(
    string? ToMethod,
    string? FromMethod,
    MethodAccess Access,
    bool UseCollectionsMarshal,
    bool UseNullableSyntax,
    bool UseSetCapacity,
    bool UseNonEnumeratedCount);
