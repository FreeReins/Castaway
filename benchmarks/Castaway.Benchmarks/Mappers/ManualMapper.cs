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
}
