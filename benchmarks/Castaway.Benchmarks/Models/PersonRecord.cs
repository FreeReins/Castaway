namespace Castaway.Benchmarks.Models;

/// <summary>Person as a positional record, created through its constructor.</summary>
public record PersonRecord(
    int Id,
    Guid ExternalId,
    string FirstName,
    string LastName,
    string? Email,
    string Phone,
    DateTime BirthDate,
    decimal Balance,
    bool IsVerified,
    Status Status);
