using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Heimevernet_Prosjekt.Services;
using static Heimevernet_Prosjekt.Helpers.TimeFormat;

namespace Heimevernet_Prosjekt.Helpers;

// The words on the Behov list (Views/ResourceNeed/List.cshtml) (help with AI).
// They were in @functions in the view; Views/ResourceNeed/_ViewImports.cshtml makes them usable there
public static class NeedListText
{
    // "12.11." or empty when there is no time
    public static string DayText(DateTime? utc) => utc == null ? "" : ToOslo(utc.Value).ToString("dd.MM.");

    // "12.11.2026 21:51" or empty, for Eksporter
    public static string FullText(DateTime? utc) => utc == null ? "" : OsloTime(utc.Value);

    // The status as plain text for Eksporter (no icons)
    public static string StatusLabel(NeedStatus s) => s switch
    {
        NeedStatus.Vurderes => "Vurderes",
        NeedStatus.Tildelt => "Tildelt",
        NeedStatus.LeverTilbake => "Lever tilbake",
        NeedStatus.Lost => "Løst",
        _ => "Ny"
    };

    // The kommune as "Kristiansand", the same as the area at the top (Services/RegionList.cs)
    public static string Place(ResourceNeedViewModel n) => RegionList.PlaceOf(n.Municipality, n.City);

    // The small line under the name: when it was reported / is needed / was closed
    public static string When(ResourceNeedViewModel n) =>
        n.Status == NeedStatus.LeverTilbake ? $"avsluttet {DayText(n.ClosedAt)} · ikke alt er levert tilbake"
        : n.ClosedAt != null ? $"avsluttet {DayText(n.ClosedAt)}"
        : n.Urgency == NeedUrgency.Planlagt ? $"trengs {DayText(n.NeededFrom)}"
        : $"meldt for {(n.CreatedAt == null ? "" : SinceText(DateTime.UtcNow - n.CreatedAt.Value))} siden";

    // "2 × Bil, 1 × Aggregat"
    public static string Items(ResourceNeedViewModel n) =>
        n.Items.Count == 0 ? n.Type : string.Join(", ", n.Items.Select(i => $"{i.Quantity} × {i.Type}"));

    // Next to the status: how much is covered, or how much is still out
    public static string CoverText(ResourceNeedViewModel n) => n.Status switch
    {
        NeedStatus.Lost => "",
        NeedStatus.LeverTilbake => $"{n.OutCount} ute",
        _ => n.Quantity == 0 ? "" : $"{n.Covered}/{n.Quantity}"
    };
}