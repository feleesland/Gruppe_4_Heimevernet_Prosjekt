namespace Heimevernet_Prosjekt.Models;

/// <summary>
/// A point on the map. Latitude and longitude always belong together, so they are kept in one value (help with AI).
/// A readonly record struct: it can't be changed after it is made, and two coordinates with the same numbers are equal
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/record">Records (C#)</seealso>
public readonly record struct Coordinate(double Latitude, double Longitude)
{
    // The position of a resource or a need, or null when it has no place on the map yet.
    // The database keeps Latitude and Longitude as two columns, so the models use this to get them as one value
    public static Coordinate? From(double? latitude, double? longitude) =>
        latitude is double lat && longitude is double lng ? new Coordinate(lat, lng) : null;
}