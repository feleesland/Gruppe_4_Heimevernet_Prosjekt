using Heimevernet_Prosjekt.Models;

namespace Heimevernet_Prosjekt.Services
{
    /// <summary>
    /// Distance between two points on the earth, used for the radius around needs and the resource search (help with AI)
    /// </summary>
    /// <seealso href="https://en.wikipedia.org/wiki/Haversine_formula">Haversine formula (Wikipedia)</seealso>
    public static class GeoDistance
    {
        private const double EarthRadiusKm = 6371;

        // Distance in kilometres along the earth's surface between two coordinates
        public static double DistanceInKm(Coordinate from, Coordinate to)
        {
            var deltaLatitude = DegreesToRadians(to.Latitude - from.Latitude);
            var deltaLongitude = DegreesToRadians(to.Longitude - from.Longitude);

            var a = Math.Sin(deltaLatitude / 2) * Math.Sin(deltaLatitude / 2) +
                    Math.Cos(DegreesToRadians(from.Latitude)) * Math.Cos(DegreesToRadians(to.Latitude)) *
                    Math.Sin(deltaLongitude / 2) * Math.Sin(deltaLongitude / 2);

            return EarthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        // Degrees to radians, which Math.Sin and Math.Cos expect
        private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180;
    }
}