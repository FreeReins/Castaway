namespace Castaway.Benchmarks.Models;

[MapsTo(typeof(OrderLineDto), Direction = MapDirection.To)]
[MapsTo(typeof(OrderLineRecord), Direction = MapDirection.To)]
public class OrderLine
{
    public int ProductId { get; set; }

    public string ProductName { get; set; } = "";

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }
}
