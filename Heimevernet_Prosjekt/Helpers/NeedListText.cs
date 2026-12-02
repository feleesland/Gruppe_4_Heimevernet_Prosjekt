using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Heimevernet_Prosjekt.Services;
using static Heimevernet_Prosjekt.Helpers.TimeFormat;

namespace Heimevernet_Prosjekt.Helpers;

/// <summary>
/// The words on the Behov list (Views/ResourceNeed/List.cshtml) (help with AI).
/// They were in @functions in the view; Views/ResourceNeed/_ViewImports.cshtml makes them usable there
/// </summary>
public static class NeedListText
{
    // Dates (empty when there is no time): DayText "12.11." on the list, FullText "12.11.2026 21:51" and StatusLabel (no icons) for Eksporter
    public static string DayText(DateTime? utc) => utc == null ? "" : ToOslo(utc.Value).ToString("dd.MM.");

    public static string FullText(DateTime? utc) => utc == null ? "" : OsloTime(utc.Value);

    public static string StatusLabel(NeedStatus s) => s switch
    {
        NeedStatus.Vurderes => "Vurderes",
        NeedStatus.Tildelt => "Tildelt",
        NeedStatus.LeverTilbake => "Lever tilbake",
        NeedStatus.Lost => "Løst",
        _ => "Ny"
    };

    // The text on each row: the kommune (the same as the area at the top, Services/RegionList.cs), when it was reported, is needed or was closed,
    // what is needed ("2 × Bil, 1 × Aggregat"), and next to the status how much is covered or still out
    public static string Place(ResourceNeedViewModel n) => RegionList.PlaceOf(n.Municipality, n.City);

    public static string When(ResourceNeedViewModel n) =>
        n.Status == NeedStatus.LeverTilbake ? $"avsluttet {DayText(n.ClosedAt)} · ikke alt er levert tilbake"
        : n.ClosedAt != null ? $"avsluttet {DayText(n.ClosedAt)}"
        : n.Urgency == NeedUrgency.Planlagt ? $"trengs {DayText(n.NeededFrom)}"
        : $"meldt for {(n.CreatedAt == null ? "" : SinceText(DateTime.UtcNow - n.CreatedAt.Value))} siden";

    public static string Items(ResourceNeedViewModel n) =>
        n.Items.Count == 0 ? n.Type : string.Join(", ", n.Items.Select(i => $"{i.Quantity} × {i.Type}"));

    public static string CoverText(ResourceNeedViewModel n) => n.Status switch
    {
        NeedStatus.Lost => "",
        NeedStatus.LeverTilbake => $"{n.OutCount} ute",
        _ => n.Quantity == 0 ? "" : $"{n.Covered}/{n.Quantity}"
    };
}