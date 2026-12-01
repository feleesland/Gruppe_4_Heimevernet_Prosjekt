using System.Globalization;

namespace Heimevernet_Prosjekt.Helpers;

// Dates and times as Norwegian text (help with AI). Times are saved as UTC and shown in Norwegian time
// Docs: Converting times between time zones - https://learn.microsoft.com/dotnet/standard/datetime/converting-between-time-zones
public static class TimeFormat
{
    private static readonly TimeZoneInfo Oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");

    // "08.11.2026 21:51"
    public static string OsloTime(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Oslo).ToString("dd.MM.yyyy HH:mm");

    // "08.11 21:51"
    public static string OsloShort(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Oslo).ToString("dd.MM HH:mm");

    // How long something lasted: "40 min", "5 t" or "3 d"
    public static string DurationText(TimeSpan t) =>
        t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min" : t.TotalHours < 48 ? $"{(int)t.TotalHours} t" : $"{(int)t.TotalDays} d";
}