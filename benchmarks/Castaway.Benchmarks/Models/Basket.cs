namespace Castaway.Benchmarks.Models;

/// <summary>Collections built as an array, a list, a set and an array-backed read-only list.</summary>
public class Basket
{
    public OrderLineDto[] Lazy { get; set; } = [];

    public List<OrderLineDto> Indexed { get; set; } = [];

    public HashSet<OrderLineDto> Unique { get; set; } = [];

    public IReadOnlyList<OrderLineDto> Empty { get; set; } = [];
}
