namespace Castaway.Benchmarks.Models;

/// <summary>The objects every benchmark maps.</summary>
public static class TestData
{
    public static Person Person() => new()
    {
        Id = 42,
        ExternalId = Guid.NewGuid(),
        FirstName = "Ada",
        LastName = "Lovelace",
        Email = "ada@example.com",
        Phone = "555-0100",
        BirthDate = new DateTime(1815, 12, 10),
        Balance = 1234.56m,
        IsVerified = true,
        Status = Status.Active,
    };

    public static List<Person> People(int count = 20) => Enumerable.Range(0, count)
        .Select(i =>
        {
            var person = Person();
            person.Id = i;
            return person;
        })
        .ToList();

    public static Order Order(int lines = 20) => new()
    {
        Id = 7,
        PlacedAt = new DateTime(2026, 12, 1),
        Customer = new Customer { Id = 1, Name = "Ada", Email = "ada@example.com" },
        Lines = Lines(lines),
        Tags = ["gift", "express", "fragile"],
    };

    public static BasketEntity Basket(int lines = 20) => new()
    {
        Lazy = Lines(lines),
        Indexed = Lines(lines),
        Unique = Lines(lines),
        Empty = [],
    };

    private static List<OrderLine> Lines(int count) => Enumerable.Range(0, count)
        .Select(i => new OrderLine { ProductId = i, ProductName = "Product " + i, Quantity = i % 5, UnitPrice = i * 1.25m })
        .ToList();
}
