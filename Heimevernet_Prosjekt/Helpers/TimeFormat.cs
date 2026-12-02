namespace Heimevernet_Prosjekt.Helpers;

/// <summary>
/// Norwegian time for the whole site (help with AI). Times are saved as UTC and shown in Norwegian time.
/// Views get these through Views/_ViewImports.cshtml; C# files use "using static Heimevernet_Prosjekt.Helpers.TimeFormat"
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/standard/datetime/converting-between-time-zones">Converting times between time zones</seealso>
public static class TimeFormat
{
    private static readonly TimeZoneInfo Oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");

    // Converting between UTC (saved in the database) and Norwegian time (shown on pages and typed in forms).
    // The versions with DateTime? keep null as null
    public static DateTime ToOslo(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, Oslo);
    public static DateTime? ToOslo(DateTime? utc) => utc == null ? null : ToOslo(utc.Value);

    public static DateTime FromOslo(DateTime norwegianTime) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(norwegianTime, DateTimeKind.Unspecified), Oslo);
    public static DateTime? FromOslo(DateTime? norwegianTime) => norwegianTime == null ? null : FromOslo(norwegianTime.Value);

    // Times as text: OsloTime "08.11.2026 21:51", OsloShort "08.11 21:51", OsloDate "08.11.2026" and OsloClock "21:51"
    public static string OsloTime(DateTime utc) => ToOslo(utc).ToString("dd.MM.yyyy HH:mm");
    public static string OsloShort(DateTime utc) => ToOslo(utc).ToString("dd.MM HH:mm");
    public static string OsloDate(DateTime utc) => ToOslo(utc).ToString("dd.MM.yyyy");
    public static string OsloClock(DateTime utc) => ToOslo(utc).ToString("HH:mm");

    // Time spans as short text. DurationText is how long something lasted ("40 min", "5 t" or "3 d").
    // SinceText is how long since or until, and says "nå" under a minute (Oversikt and Behov).
    // RecentText is "14:10" today, "i går 22:15" yesterday, otherwise "12.11 22:15" (Aktive kriser on the front page)
    public static string DurationText(TimeSpan t) =>
        t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min" : t.TotalHours < 48 ? $"{(int)t.TotalHours} t" : $"{(int)t.TotalDays} d";

    public static string SinceText(TimeSpan t) =>
        t.TotalMinutes < 1 ? "nå"
        : t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min"
        : t.TotalDays < 1 ? $"{(int)t.TotalHours} t"
        : $"{(int)t.TotalDays} d";

    public static string RecentText(DateTime utc)
    {
        var local = ToOslo(utc);
        var today = ToOslo(DateTime.UtcNow).Date;
        return local.Date == today ? local.ToString("HH:mm")
            : local.Date == today.AddDays(-1) ? "i går " + local.ToString("HH:mm")
            : local.ToString("dd.MM HH:mm");
    }
}