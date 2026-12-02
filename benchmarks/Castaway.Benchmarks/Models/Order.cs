namespace Castaway.Benchmarks.Models;

/// <summary>An object with a nested object, a list of nested objects and a list of strings.</summary>
[MapsTo(typeof(OrderDto), Direction = MapDirection.To)]
[MapsTo(typeof(OrderRecord), Direction = MapDirection.To)]
public class Order
{
    public int Id { get; set; }

    public DateTime PlacedAt { get; set; }

    public Customer Customer { get; set; } = new();

    public List<OrderLine> Lines { get; set; } = [];

    public List<string> Tags { get; set; } = [];
}
