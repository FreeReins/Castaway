namespace Castaway.Model;

/// <summary>How a member pair is named in messages, e.g. <c>RecipeEntity.Tags</c> and <c>string</c>.</summary>
internal sealed record MemberLabels(string Source, string SourceType, string Destination, string DestinationType);
