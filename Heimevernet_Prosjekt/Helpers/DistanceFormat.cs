using System.Globalization;

namespace Heimevernet_Prosjekt.Helpers;

/// <summary>
/// Distances and coordinates as text (help with AI)
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/standard/base-types/standard-numeric-format-strings">Microsoft Docs</seealso>
public static class DistanceFormat
{
    private static readonly CultureInfo Norwegian = CultureInfo.GetCultureInfo("nb-NO");

    // Distances on the pages: KmText "800 m" or "1,2 km", RadiusText (the radius of a need) "500 m" or "5 km"
    public static string KmText(double km) => km < 1 ? $"{Math.Round(km * 100) * 10:0} m" : km.ToString("0.0", Norwegian) + " km";

    public static string RadiusText(double km) => km < 1 ? $"{km * 1000:0} m" : km.ToString("0.#", Norwegian) + " km";

    // A number with a dot, not a comma, for the map's data-lat / data-lng (JavaScript reads 58.1, not 58,1)
    public static string Invariant(double value) => value.ToString(CultureInfo.InvariantCulture);
}