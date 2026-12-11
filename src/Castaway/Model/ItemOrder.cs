namespace Castaway.Model;

/// <summary>The order <c>[MapOrderBy]</c> reads a collection's items in.</summary>
/// <param name="Property">The item's property to order by.</param>
/// <param name="Descending">True for the highest value first.</param>
internal sealed record ItemOrder(string Property, bool Descending)
{
    /// <summary>The items of <paramref name="read"/> in order, with <paramref name="item"/> naming one in the lambda.</summary>
    public string Apply(string read, string item) =>
        $"global::System.Linq.Enumerable.OrderBy{(Descending ? "Descending" : string.Empty)}({read}, {item} => {item}.{Property})";
}
