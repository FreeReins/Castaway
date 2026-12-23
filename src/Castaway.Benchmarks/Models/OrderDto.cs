namespace Castaway.Benchmarks.Models;

public class OrderDto
{
    public int Id { get; set; }

    public DateTime PlacedAt { get; set; }

    public CustomerDto Customer { get; set; } = new();

    public List<OrderLineDto> Lines { get; set; } = [];

    public List<string> Tags { get; set; } = [];
}
