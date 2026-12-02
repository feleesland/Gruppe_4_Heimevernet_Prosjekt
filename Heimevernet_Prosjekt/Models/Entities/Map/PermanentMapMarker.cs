using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.Entities;

/// <summary>
/// A fixed place on the map: police, fire station or hospital (the data is in DataAccess/Configurations/MapConfiguration.cs)
/// </summary>
public class PermanentMapMarker
{
    public int Id { get; init; }

    [Required]
    public string Name { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string IconType { get; init; } = string.Empty;

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}