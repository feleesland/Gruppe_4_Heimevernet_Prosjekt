using Heimevernet_Prosjekt.Models.Entities;

namespace Heimevernet_Prosjekt.Models.ViewModels.Home
{
    /// <summary>
    /// One crisis on the front page ("Aktive kriser" / "Nylig løst"). Everyone sees the name, place and the latest
    /// "Info til innbyggere"; ItemsText, Covered and Quantity are only shown to admin and operator (help with AI)
    /// </summary>
    public class CrisisCardViewModel
    {
        public int Id { get; init; }
        public string Name { get; set; } = string.Empty;
        public NeedUrgency Urgency { get; set; }
        public string Place { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
        public DateTime? NeededFrom { get; set; }
        public DateTime? NeededTo { get; set; }
        public DateTime? ClosedAt { get; set; }
        public string LatestText { get; init; } = string.Empty;
        public DateTime LatestAt { get; init; }
        public int UpdateCount { get; init; }
        public string ItemsText { get; init; } = string.Empty;
        public int Covered { get; init; }
        public int Quantity { get; set; }
    }
}