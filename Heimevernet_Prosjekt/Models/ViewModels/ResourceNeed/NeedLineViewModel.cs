using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed
{
    /// <summary>
    /// One line on the need page: what is needed, requests sent, and suggestions (help with AI)
    /// </summary>
    public class NeedLineViewModel
    {
        public int ItemId { get; init; }
        public string Type { get; set; } = string.Empty;
        public int Quantity { get; set; }

        // How many owners have said yes
        public int Accepted { get; init; }
        public bool IsCovered => Accepted >= Quantity;

        public List<RequestRowViewModel> Requests { get; init; } = new();
        public List<SuggestionViewModel> Suggestions { get; init; } = new();
    }

    /// <summary>
    /// One request on a line: the resource, the owner, the status and when it was sent, delivered and returned
    /// </summary>
    public class RequestRowViewModel
    {
        public int Id { get; init; }
        public string ResourceName { get; init; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string? OwnerPhone { get; set; }
        public RequestStatus Status { get; set; }
        public bool Unanswered { get; init; }
        public DeliveryMethod? Delivery { get; set; }
        public DateTime SentAt { get; init; }
        public DateTime AnswerBy { get; set; }
        public bool ConfirmedByPhone { get; set; }
        public string? Comment { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public DateTime? ReturnedAt { get; set; }
    }

    /// <summary>
    /// A free resource of the same type that can be asked, with how far away it is
    /// </summary>
    public class SuggestionViewModel
    {
        public int ResourceId { get; init; }
        public string Name { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string? OwnerPhone { get; set; }

        // Empty when the resource has no position
        public double? DistanceKm { get; init; }
        public bool InsideCircle { get; init; }

        // For the dots in the map on the need page
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
    }
}