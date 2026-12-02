using System.Globalization;

namespace Heimevernet_Prosjekt.Helpers;

// Norwegian time for the whole site (help with AI). Times are saved as UTC and shown in Norwegian time.
// Views get these through Views/_ViewImports.cshtml; C# files use "using static Heimevernet_Prosjekt.Helpers.TimeFormat"
// Docs: Converting times between time zones - https://learn.microsoft.com/dotnet/standard/datetime/converting-between-time-zones
public static class TimeFormat
{
    private static readonly TimeZoneInfo Oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");

    // UTC from the database to Norwegian time
    public static DateTime ToOslo(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Oslo);
    public static DateTime? ToOslo(DateTime? utc) => utc == null ? null : ToOslo(utc.Value);

    // Norwegian time from a form to UTC for the database
    public static DateTime FromOslo(DateTime norwegianTime) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(norwegianTime, DateTimeKind.Unspecified), Oslo);
    public static DateTime? FromOslo(DateTime? norwegianTime) => norwegianTime == null ? null : FromOslo(norwegianTime.Value);

    // "08.11.2026 21:51"
    public static string OsloTime(DateTime utc) => ToOslo(utc).ToString("dd.MM.yyyy HH:mm");

    // "08.11 21:51"
    public static string OsloShort(DateTime utc) => ToOslo(utc).ToString("dd.MM HH:mm");

    // "08.11.2026"
    public static string OsloDate(DateTime utc) => ToOslo(utc).ToString("dd.MM.yyyy");

    // "21:51"
    public static string OsloClock(DateTime utc) => ToOslo(utc).ToString("HH:mm");

    // How long something lasted: "40 min", "5 t" or "3 d"
    public static string DurationText(TimeSpan t) =>
        t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min" : t.TotalHours < 48 ? $"{(int)t.TotalHours} t" : $"{(int)t.TotalDays} d";

    // How long since or until: "nå", "12 min", "5 t" or "9 d" (Oversikt and Behov)
    public static string SinceText(TimeSpan t) =>
        t.TotalMinutes < 1 ? "nå"
        : t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min"
        : t.TotalDays < 1 ? $"{(int)t.TotalHours} t"
        : $"{(int)t.TotalDays} d";

    // "14:10" today, "i går 22:15", otherwise "12.11 22:15" (Aktive kriser on the front page)
    public static string RecentText(DateTime utc)
    {
        var local = ToOslo(utc);
        var today = ToOslo(DateTime.UtcNow).Date;
        return local.Date == today ? local.ToString("HH:mm")
            : local.Date == today.AddDays(-1) ? "i går " + local.ToString("HH:mm")
            : local.ToString("dd.MM HH:mm");
    }
}