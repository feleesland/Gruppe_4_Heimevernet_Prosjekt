using Heimevernet_Prosjekt.Models.Entities;
using Heimevernet_Prosjekt.Models.ViewModels.ResourceNeed;
using static Heimevernet_Prosjekt.Helpers.NeedPageText;
using static Heimevernet_Prosjekt.Helpers.TimeFormat;

namespace Heimevernet_Prosjekt.Helpers;

/// <summary>
/// Eksporter on the need page (help with AI): one row per request (a line without requests gets one row of its own).
/// CSV gets the rows; JSON gets the need with the rows inside. Made in the browser by resource-export.js
/// </summary>
public static class NeedExport
{
    public static Dictionary<string, object?> ExportData(ResourceNeedViewModel need)
    {
        static string? Time(DateTime? utc) => utc == null ? null : OsloTime(utc.Value);
        var rows = need.Lines.SelectMany(line =>
            (line.Requests.Count == 0 ? new RequestRowViewModel?[] { null } : line.Requests.Select(r => (RequestRowViewModel?)r))
            .Select(r => new Dictionary<string, object?>
            {
                ["Linje"] = line.Type,
                ["Antall"] = line.Quantity,
                ["Dekket"] = $"{Math.Min(line.Accepted, line.Quantity)} av {line.Quantity}",
                ["Ressurs"] = r?.ResourceName,
                ["Eier"] = r?.OwnerName,
                ["Telefon"] = r?.OwnerPhone,
                ["Status"] = r == null ? "Ikke spurt" : StatusBadge(r).Text,
                ["Sendt"] = Time(r?.SentAt),
                ["Levert"] = Time(r?.DeliveredAt),
                ["Levert tilbake"] = Time(r?.ReturnedAt)
            })).ToList();
        return new Dictionary<string, object?>
        {
            ["Behov"] = need.Name,
            ["Id"] = need.Id,
            ["Hastegrad"] = need.Urgency == NeedUrgency.Planlagt ? "Planlagt" : "Akutt",
            ["Status"] = need.Status.ToString(),
            ["Adresse"] = string.Join(", ", new[] { need.Address, need.ZipCode, need.City }.Where(s => !string.IsNullOrWhiteSpace(s))),
            ["Radius (km)"] = need.RadiusKm,
            ["Kontaktpunkt"] = HasMeeting(need) ? need.MeetingPointName : "Samme sted som behovet",
            ["Meldt"] = Time(need.CreatedAt),
            ["Trengs fra"] = Time(need.NeededFrom),
            ["Trengs til"] = Time(need.NeededTo),
            ["Avsluttet"] = Time(need.ClosedAt),
            ["Linjer"] = rows
        };
    }
}