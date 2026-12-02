namespace Heimevernet_Prosjekt.Models;

/// <summary>
/// A point on the map. Latitude and longitude always belong together, so they are kept in one value (help with AI).
/// A readonly record struct: it can't be changed after it is made, and two coordinates with the same numbers are equal
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/record">Records (C#)</seealso>
public readonly record struct Coordinate(double Latitude, double Longitude);