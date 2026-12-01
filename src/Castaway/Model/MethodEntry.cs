namespace Castaway.Model;

/// <summary>One generated mapping method, found by the types it maps between.</summary>
/// <param name="SourceKey">The type mapped from, as <see cref="Parsing.TypeFacts.Key"/> names it.</param>
/// <param name="DestinationKey">The type mapped to.</param>
/// <param name="Method">The method, qualified with its class, ready to call.</param>
internal sealed record MethodEntry(string SourceKey, string DestinationKey, string Method);
