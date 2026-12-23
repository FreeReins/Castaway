namespace Castaway.Benchmarks.Models;

/// <summary>Order as a positional record, with a nested record and a list of records.</summary>
public record OrderRecord(int Id, DateTime PlacedAt, CustomerRecord Customer, List<OrderLineRecord> Lines, List<string> Tags);
