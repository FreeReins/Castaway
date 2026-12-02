namespace Castaway.Model;

/// <summary>
/// The property that identifies an object, such as an entity's <c>Id</c>. Updating a collection in place matches
/// items by it, so the objects already there are updated rather than replaced.
/// </summary>
/// <param name="SourceName">The property read from a source item.</param>
/// <param name="DestinationName">The property read from a destination item.</param>
/// <param name="TypeName">The destination property's type, as written in code.</param>
/// <param name="IsReference">True when the key is a reference type, such as <c>string</c>, so it's checked for null.</param>
internal sealed record ItemKey(string SourceName, string DestinationName, string TypeName, bool IsReference);
