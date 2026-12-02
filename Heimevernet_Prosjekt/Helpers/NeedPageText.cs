using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using Heimevernet_Prosjekt.Services;
using static Heimevernet_Prosjekt.Helpers.DistanceFormat;
using static Heimevernet_Prosjekt.Helpers.TimeFormat;

namespace Heimevernet_Prosjekt.Helpers;

/// <summary>
/// The words on the need page (ResourceNeed/index.cshtml and the parts in NeedPage/): the badges, the notes under each line,
/// and the kontaktpunkt (help with AI). They were in @functions in the view; Views/ResourceNeed/_ViewImports.cshtml makes them usable in every part
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/using-directive#the-static-modifier">Microsoft Docs</seealso>
public static class NeedPageText
{
    // Badges as icon + text, not colour alone: StatusBadge for one request, LineBadge for a whole line.
    // In StatusBadge the "when" lines must come before plain Godtatt
    public static (string Text, string Css) StatusBadge(RequestRowViewModel r) => r.Status switch
    {
        RequestStatus.Sendt when r.Unanswered => ("Ikke svart", "text-bg-secondary"),
        RequestStatus.Sendt => ($"⏳ Venter · svar innen {OsloShort(r.AnswerBy)}", "text-bg-warning"),
        RequestStatus.Godtatt when r.ReturnedAt != null => ($"↩︎ Levert tilbake {OsloShort(r.ReturnedAt.Value)}", "text-bg-light"),
        RequestStatus.Godtatt when r.DeliveredAt != null => ($"📦 Levert {OsloShort(r.DeliveredAt.Value)} · i bruk", "text-bg-info"),
        RequestStatus.Godtatt => ((r.Delivery == DeliveryMethod.Hentes ? "✓ Godtatt · må hentes" : "✓ Godtatt · leverer") + (r.ConfirmedByPhone ? " · ☎" : ""), "text-bg-success"),
        RequestStatus.Avslatt => ("✗ Avslått" + (r.ConfirmedByPhone ? " · ☎" : ""), "text-bg-secondary"),
        RequestStatus.IkkeLengerNodvendig => ("Ikke lenger nødvendig", "text-bg-light"),
        _ => ("Avbrutt", "text-bg-secondary")
    };

    public static (string Text, string Css) LineBadge(NeedLineViewModel line) =>
        line.IsCovered ? ("✓ Dekket", "text-bg-success")
        : line.Accepted > 0 ? ($"◐ {line.Accepted} av {line.Quantity}", "text-bg-warning")
        : line.Requests.Any(r => r.Status == RequestStatus.Sendt) ? ($"⏳ 0 av {line.Quantity}", "text-bg-warning")
        : ($"○ 0 av {line.Quantity}", "text-bg-danger");

    // The short note under each line: who has said yes, how many we wait for, and how many are free.
    // FreeText uses the same words as «Mangler» on Oversikt: "3 ledige innen 5 km", "ingen innen 5 km · nærmeste 7,2 km" or "ingen ledige i hele området"
    public static string FreeText(NeedLineViewModel line, string radiusText)
    {
        if (line.Suggestions.Count == 0) return "ingen ledige i hele området";
        var inside = line.Suggestions.Count(s => s.InsideCircle);
        if (inside > 0) return $"{inside} {(inside == 1 ? "ledig" : "ledige")} innen {radiusText}";
        var known = line.Suggestions.Where(s => s.DistanceKm != null).Select(s => s.DistanceKm!.Value).ToList();
        return known.Count > 0 ? $"ingen innen {radiusText} · nærmeste {KmText(known.Min())}" : $"ingen innen {radiusText}";
    }

    public static string LineNote(NeedLineViewModel line, bool active, string radiusText)
    {
        var parts = new List<string>();
        var yes = line.Requests.Where(r => r.Status == RequestStatus.Godtatt && r.ReturnedAt == null).ToList();
        if (yes.Count == 1)
        {
            var r = yes[0];
            parts.Add(r.DeliveredAt != null ? $"{r.OwnerName}: levert" : r.Delivery == DeliveryMethod.Hentes ? $"{r.OwnerName}: må hentes" : $"{r.OwnerName} leverer");
        }
        else if (yes.Count > 1)
        {
            parts.Add(string.Join(", ", yes.Take(2).Select(r => r.OwnerName)) + (yes.Count > 2 ? $" +{yes.Count - 2}" : "") + " har sagt ja");
        }
        var waiting = line.Requests.Count(r => r.Status == RequestStatus.Sendt && !r.Unanswered);
        var unanswered = line.Requests.Count(r => r.Status == RequestStatus.Sendt && r.Unanswered);
        if (waiting > 0) parts.Add($"venter på {waiting}");
        if (unanswered > 0) parts.Add($"{unanswered} ikke svart");
        // Nobody is being asked: say if anyone has been asked, and how many are free
        if (active && !line.IsCovered && waiting + unanswered == 0)
        {
            if (line.Requests.Count == 0) parts.Add("ingen spurt");
            parts.Add(FreeText(line, radiusText));
        }
        return parts.Count == 0 ? "" : string.Join(" · ", parts);
    }

    // How far a suggestion is: "1,2 km", "4,6 km · utenfor sirkelen" or "ukjent avstand"
    public static string DistanceText(SuggestionViewModel s) =>
        s.DistanceKm == null ? "ukjent avstand" : KmText(s.DistanceKm.Value) + (s.InsideCircle ? "" : " · utenfor sirkelen");

    // Kontaktpunkt: HasMeeting is true when the need has its own (otherwise it is the same place as the need).
    // MeetingKm is how far it is from the need, with the same GeoDistance as the rest of the site
    public static bool HasMeeting(ResourceNeedViewModel need) => need.MeetingLatitude != null && need.MeetingLongitude != null;

    public static double? MeetingKm(ResourceNeedViewModel need) =>
        HasMeeting(need) && need.Latitude != null && need.Longitude != null
            ? GeoDistance.DistanceInKm(
                new Coordinate(need.Latitude.Value, need.Longitude.Value),
                new Coordinate(need.MeetingLatitude!.Value, need.MeetingLongitude!.Value))
            : null;
}