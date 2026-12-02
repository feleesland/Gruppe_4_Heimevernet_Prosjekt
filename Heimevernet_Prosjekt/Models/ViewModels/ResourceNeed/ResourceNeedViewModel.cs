using System.ComponentModel.DataAnnotations;
using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed
{
    /// <summary>
    /// A need as it is shown on the need page and the Behov list, with the lines, the status and who reported it
    /// </summary>
    public class ResourceNeedViewModel
    {
        public int? Id { get; init; }

        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string Description { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Type { get; set; } = string.Empty;
        public string? OwnerId { get; set; }
        public bool OwnerRemoved { get; set; }

        // Position on the map
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public Coordinate? Position => Coordinate.From(Latitude, Longitude);

        // Address (used to find the position on the map)
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? ZipCode { get; set; }

        // When the need was reported (only shown, never typed in)
        public DateTime? CreatedAt { get; init; }

        // Akutt/Planlagt, radius, time and status (only shown here)
        public NeedUrgency Urgency { get; set; }
        public double RadiusKm { get; set; }
        public DateTime? NeededFrom { get; set; }
        public DateTime? NeededTo { get; set; }

        // Kontaktpunkt (empty = the same place as the need)
        public string? MeetingPointName { get; set; }
        public double? MeetingLatitude { get; set; }
        public double? MeetingLongitude { get; set; }
        public Coordinate? MeetingPosition => Coordinate.From(MeetingLatitude, MeetingLongitude);
        // Who reported the need, from the account (shown as «Meldt … av Ola · ☎ …») (help with AI)
        public string? ReportedByName { get; set; }
        public string? ReportedByPhone { get; set; }
        public DateTime? ClosedAt { get; set; }
        // Ny, Vurderes, Tildelt or Løst (worked out in the controller)
        public NeedStatus Status { get; set; }
        // Shown next to the status: "Vurderes · 2/4", or "Lever tilbake · 2 ute" (help with AI)
        public int Covered { get; init; }
        public int Quantity { get; set; }
        public int OutCount { get; init; }
        // The municipality (region), e.g. "KRISTIANSAND"
        public string? Municipality { get; set; }

        // The lines, e.g. "2 × Motoriserte kjøretøy"
        public List<ResourceNeedItem> Items { get; init; } = new();

        // The lines with requests and suggestions (the need page)
        public List<NeedLineViewModel> Lines { get; set; } = new();
    }
}