using Castaway.Benchmarks.Models;

namespace Castaway.Benchmarks.Mappers;

/// <summary>Hand-written mapping: the baseline a generator should match.</summary>
public static class ManualMapper
{
    public static PersonDto Map(Person source) => new()
    {
        Id = source.Id,
        ExternalId = source.ExternalId,
        FirstName = source.FirstName,
        LastName = source.LastName,
        Email = source.Email,
        Phone = source.Phone,
        BirthDate = source.BirthDate,
        Balance = source.Balance,
        IsVerified = source.IsVerified,
        Status = source.Status,
    };

    /// <summary>The loop most people write: a list at its final size, filled with Add.</summary>
    public static List<PersonDto> Map(List<Person> source)
    {
        var result = new List<PersonDto>(source.Count);
        foreach (var person in source)
        {
            result.Add(Map(person));
        }

        return result;
    }

    public static OrderDto Map(Order source)
    {
        var lines = new List<OrderLineDto>(source.Lines.Count);
        foreach (var line in source.Lines)
        {
            lines.Add(new OrderLineDto { ProductId = line.ProductId, ProductName = line.ProductName, Quantity = line.Quantity, UnitPrice = line.UnitPrice });
        }

        return new OrderDto
        {
            Id = source.Id,
            PlacedAt = source.PlacedAt,
            Customer = new CustomerDto { Id = source.Customer.Id, Name = source.Customer.Name, Email = source.Customer.Email },
            Lines = lines,
            Tags = new List<string>(source.Tags),
        };
    }

    public static PersonRecord MapRecord(Person source) => new(
        source.Id,
        source.ExternalId,
        source.FirstName,
        source.LastName,
        source.Email,
        source.Phone,
        source.BirthDate,
        source.Balance,
        source.IsVerified,
        source.Status);

    public static OrderRecord MapRecord(Order source)
    {
        var lines = new List<OrderLineRecord>(source.Lines.Count);
        foreach (var line in source.Lines)
        {
            lines.Add(new OrderLineRecord(line.ProductId, line.ProductName, line.Quantity, line.UnitPrice));
        }

        var customer = new CustomerRecord(source.Customer.Id, source.Customer.Name, source.Customer.Email);
        return new OrderRecord(source.Id, source.PlacedAt, customer, lines, new List<string>(source.Tags));
    }

    /// <summary>The loops most people write: exact sizes where the count is at hand, a list otherwise.</summary>
    public static Basket Map(BasketEntity source)
    {
        var lazy = new List<OrderLineDto>();
        foreach (var line in source.Lazy)
        {
            lazy.Add(Map(line));
        }

        var indexed = new List<OrderLineDto>(source.Indexed.Count);
        foreach (var line in source.Indexed)
        {
            indexed.Add(Map(line));
        }

        var unique = new HashSet<OrderLineDto>(source.Unique.Count);
        foreach (var line in source.Unique)
        {
            unique.Add(Map(line));
        }

        var empty = new OrderLineDto[source.Empty.Count];
        for (var i = 0; i < empty.Length; i++)
        {
            empty[i] = Map(source.Empty[i]);
        }

        return new Basket { Lazy = lazy.ToArray(), Indexed = indexed, Unique = unique, Empty = empty };
    }

    private static OrderLineDto Map(OrderLine line) =>
        new() { ProductId = line.ProductId, ProductName = line.ProductName, Quantity = line.Quantity, UnitPrice = line.UnitPrice };
}
