namespace Castaway.Benchmarks.Models;

/// <summary>A flat object with ten common property types.</summary>
[MapsTo(typeof(PersonDto), Direction = MapDirection.To)]
[MapsTo(typeof(PersonRecord), Direction = MapDirection.To)]
public class Person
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
