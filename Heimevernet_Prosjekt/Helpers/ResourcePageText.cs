using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.Resource;
using static Heimevernet_Prosjekt.Helpers.TimeFormat;

namespace Heimevernet_Prosjekt.Helpers;

/// <summary>
/// The words on the resource page (Views/Resource/index.cshtml) and «Mine forespørsler» (Views/ResourceRequest/Mine.cshtml)
/// (help with AI). They were in @functions in the views. Icon + text, not colour alone
/// </summary>
public static class ResourcePageText
{
    // "12.11.2026 21:51", or null when there is no time (for Eksporter)
    public static string? When(DateTime? utc) => utc == null ? null : OsloTime(utc.Value);

    // Badges and chips as icon + text, not colour alone. StatusLook uses the same status-* classes as Ressursoversikt (resource-list.css),
    // AnswerChip shows one answer ("✓ Hengerfeste", "Effekt: 5 kW"), and OwnerStatus is the owner's own answer on «Mine forespørsler»
    public static (string Icon, string Css) StatusLook(string? status) => status switch
    {
        "Ledig" => ("ti-circle-check", "status-ok"),
        "Ledig senere" => ("ti-clock", "status-grey"),
        "I bruk" => ("ti-hourglass", "status-grey"),
        "Lever tilbake" => ("ti-arrow-back-up", "status-return"),
        "Ikke tilgjengelig" => ("ti-ban", "status-grey"),
        "Ugyldig" => ("ti-alert-triangle", "status-bad"),
        _ => ("ti-circle", "status-grey")
    };

    public static (string Icon, string Text) AnswerChip(ResourceAttributeValue a) => a.ResourceAttribute.Kind switch
    {
        AttributeKind.YesNo => ("ti-check", a.ResourceAttribute.Label),
        AttributeKind.Number => ("ti-hash", $"{a.ResourceAttribute.Label}: {a.Value}{(string.IsNullOrEmpty(a.ResourceAttribute.Unit) ? "" : " " + a.ResourceAttribute.Unit)}"),
        AttributeKind.Choice => ("ti-circle-dot", $"{a.ResourceAttribute.Label}: {a.Value}"),
        _ => ("ti-pencil", $"{a.ResourceAttribute.Label}: {a.Value}")
    };

    public static (string Text, string Css) OwnerStatus(OwnerRequest r) => r.Status switch
    {
        RequestStatus.Godtatt => (r.Delivery == DeliveryMethod.Hentes ? "✓ Du sa ja · blir hentet" : "✓ Du sa ja · du leverer", "text-bg-success"),
        RequestStatus.Avslatt => ("Du sa nei", "text-bg-secondary"),
        RequestStatus.IkkeLengerNodvendig => ("Ikke lenger nødvendig – takk!", "text-bg-light"),
        RequestStatus.Avbrutt => ("Avbrutt", "text-bg-secondary"),
        _ => ("Fristen gikk ut", "text-bg-secondary")
    };

    // Tilgjengelig on the resource page. DayShort starts on Monday (bit 0 = Monday).
    // DaysText gives the chosen weekdays ("alle dager", "man–fre", "helg" or "man, ons, fre").
    // Availability gives the big text ("Hele tiden", "16:00–08:00", a period or "Ikke tilgjengelig") and the small line under it
    private static readonly string[] DayShort = ["man", "tir", "ons", "tor", "fre", "lør", "søn"];

    public static string DaysText(List<int> dayBits)
    {
        var sum = dayBits.Sum();
        return sum == 127 || sum == 0 ? "alle dager" : sum == 31 ? "man–fre" : sum == 96 ? "helg"
            : string.Join(", ", Enumerable.Range(0, 7).Where(i => dayBits.Contains(1 << i)).Select(i => DayShort[i]));
    }

    public static (string Value, string Small) Availability(ResourceViewModel m, string shown, bool lentOut)
    {
        var unavailable = m.Status == "Ikke tilgjengelig";
        var fromText = m.AvailableFromTime?.ToString(@"hh\:mm") ?? "00:00";
        var toText = m.AvailableToTime?.ToString(@"hh\:mm") ?? "00:00";
        var overnight = m.AvailableFromTime > m.AvailableToTime;

        var value = unavailable ? "Ikke tilgjengelig"
            : m.AvailabilityKind == AvailabilityKind.Weekly ? (fromText == toText ? "Hele døgnet" : $"{fromText}–{toText}")
            : m.AvailabilityKind == AvailabilityKind.Period ? $"{m.AvailableFromDate:dd.MM.yyyy}–{m.AvailableToDate:dd.MM.yyyy}"
            : "Hele tiden";
        var small = unavailable
            ? (string.IsNullOrEmpty(m.UnavailableReason) ? "" : m.UnavailableReason + " · ")
              + (m.UnavailableUntil != null ? "ledig igjen " + OsloTime(m.UnavailableUntil.Value) : "ukjent når")
            : lentOut ? "ledig når den er levert tilbake"
            : (m.AvailabilityKind == AvailabilityKind.Weekly ? DaysText(m.AvailableDayBits) + (overnight ? " · over natta" : "") + " · " : "")
              + (m.FreeFrom ?? (shown == "Ledig" ? "ledig nå" : shown.ToLower()));
        return (value, small);
    }
}