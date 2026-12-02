using Heimevernet_Prosjekt.Models.Entities;
using System.ComponentModel.DataAnnotations;

namespace Heimevernet_Prosjekt.Models.Entities
{

    /// <summary>
    /// One line in a need, e.g. "2 traktorer". Requests to owners will point to a line
    /// </summary>
    public class ResourceNeedItem
    {
        public int Id { get; init; }

        // Which need the line belongs to
        public int ResourceNeedId { get; init; }
        public ResourceNeed ResourceNeed { get; init; } = null!;

        // Same fixed list as resources (ResourceTypes)
        [Required, MaxLength(100)]
        public string Type { get; set; } = string.Empty;

        [Range(1, 1000)]
        public int Quantity { get; set; } = 1;

        public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

        // The requests sent for this line
        public List<ResourceRequest> Requests { get; init; } = new();
    }
}