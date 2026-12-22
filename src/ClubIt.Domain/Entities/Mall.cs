namespace ClubIt.Domain.Entities;

/// <summary>A shopping mall (or similar compound) whose branches can be listed together by location.</summary>
public class Mall
{
    public const int DefaultRadiusMeters = 300;

    public int Id { get; set; }
    public required string Name { get; set; }
    public string? City { get; set; }
    public string? Address { get; set; }

    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>The device is considered "in the mall" within this distance of the centre point.</summary>
    public int RadiusMeters { get; set; } = DefaultRadiusMeters;

    public ICollection<Branch> Branches { get; set; } = new List<Branch>();
}
