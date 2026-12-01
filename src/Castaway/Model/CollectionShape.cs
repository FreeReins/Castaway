namespace Castaway.Model;

/// <summary>The kinds of collection the generator copies or maps item by item.</summary>
internal enum CollectionShape
{
    None,
    Array,
    List,
    IList,
    ICollection,
    IReadOnlyList,
    IReadOnlyCollection,
    IEnumerable,
    HashSet,
    ISet,

    /// <summary>Any other type that implements <c>IEnumerable&lt;T&gt;</c>: it can be read, never written.</summary>
    OtherEnumerable,
}
