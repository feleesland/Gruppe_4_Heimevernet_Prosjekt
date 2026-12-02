using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.Resource;
using static Heimevernet_Prosjekt.Helpers.TimeFormat;

namespace Heimevernet_Prosjekt.Helpers;

// The words on the resource page (Views/Resource/index.cshtml) and «Mine forespørsler» (Views/ResourceRequest/Mine.cshtml)
// (help with AI). They were in @functions in the views. Icon + text, not colour alone
public static class ResourcePageText
{
    // "12.11.2026 21:51", or null when there is no time (for Eksporter)
    public static string? When(DateTime? utc) => utc == null ? null : OsloTime(utc.Value);

    // The status as a badge: icon + css class, the same as on Ressursoversikt (status-* in resource-list.css)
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

    // One answer as a short chip: "✓ Hengerfeste", "Effekt: 5 kW", "Førerkort: BE"
    public static (string Icon, string Text) AnswerChip(ResourceAttributeValue a) => a.ResourceAttribute.Kind switch
    {
        AttributeKind.YesNo => ("ti-check", a.ResourceAttribute.Label),
        AttributeKind.Number => ("ti-hash", $"{a.ResourceAttribute.Label}: {a.Value}{(string.IsNullOrEmpty(a.ResourceAttribute.Unit) ? "" : " " + a.ResourceAttribute.Unit)}"),
        AttributeKind.Choice => ("ti-circle-dot", $"{a.ResourceAttribute.Label}: {a.Value}"),
        _ => ("ti-pencil", $"{a.ResourceAttribute.Label}: {a.Value}")
    };

    // «Mine forespørsler»: the owner's own answer as text + colour
    public static (string Text, string Css) OwnerStatus(OwnerRequest r) => r.Status switch
    {
        RequestStatus.Godtatt => (r.Delivery == DeliveryMethod.Hentes ? "✓ Du sa ja · blir hentet" : "✓ Du sa ja · du leverer", "text-bg-success"),
        RequestStatus.Avslatt => ("Du sa nei", "text-bg-secondary"),
        RequestStatus.IkkeLengerNodvendig => ("Ikke lenger nødvendig – takk!", "text-bg-light"),
        RequestStatus.Avbrutt => ("Avbrutt", "text-bg-secondary"),
        _ => ("Fristen gikk ut", "text-bg-secondary")
    };

    private static readonly string[] DayShort = ["man", "tir", "ons", "tor", "fre", "lør", "søn"];

    // The chosen weekdays: "alle dager", "man–fre", "helg" or "man, ons, fre"
    public static string DaysText(List<int> dayBits)
    {
        var sum = dayBits.Sum();
        return sum == 127 || sum == 0 ? "alle dager" : sum == 31 ? "man–fre" : sum == 96 ? "helg"
            : string.Join(", ", Enumerable.Range(0, 7).Where(i => dayBits.Contains(1 << i)).Select(i => DayShort[i]));
    }

    // Tilgjengelig on the resource page: the big text ("Hele tiden", "16:00–08:00", a period or "Ikke tilgjengelig")
    // and the small line under it (the days, why it is unavailable and until when, or when it is free)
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