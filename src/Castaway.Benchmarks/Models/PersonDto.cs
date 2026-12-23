namespace Castaway.Benchmarks.Models;

/// <summary>What Person maps to.</summary>
public class PersonDto
{
    public int Id { get; set; }

    public Guid ExternalId { get; set; }

    public string FirstName { get; set; } = "";

    public string LastName { get; set; } = "";

    public string? Email { get; set; }

    public string Phone { get; set; } = "";

    public DateTime BirthDate { get; set; }

    public decimal Balance { get; set; }

    public bool IsVerified { get; set; }

    public Status Status { get; set; }
}
