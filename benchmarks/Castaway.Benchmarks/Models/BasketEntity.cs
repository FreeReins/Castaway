namespace Castaway.Benchmarks.Models;

/// <summary>
/// Collections read through interfaces that hold a list (the usual case for entity types), plus a set and an empty
/// list: the shapes the flat and nested benchmarks don't cover.
/// </summary>
[MapsTo(typeof(Basket), Direction = MapDirection.To)]
public class BasketEntity
{
    public IEnumerable<OrderLine> Lazy { get; set; } = [];

    public IReadOnlyList<OrderLine> Indexed { get; set; } = [];

    public List<OrderLine> Unique { get; set; } = [];

    public List<OrderLine> Empty { get; set; } = [];
}
