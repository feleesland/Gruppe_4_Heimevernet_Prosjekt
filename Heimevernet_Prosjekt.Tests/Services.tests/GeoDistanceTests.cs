using Heimevernet_Prosjekt.Models;
using Heimevernet_Prosjekt.Services;
using Xunit;

namespace Heimevernet_Prosjekt.Tests.Services.tests;

/// <summary>
/// Provides tests for geographic distance calculations in kilometers.
/// </summary>
/// <remarks>
/// Verifies zero distance for identical points, symmetry between point pairs, the expected distance
/// between Oslo and Bergen, and half Earth's circumference for antipodal points.
/// </remarks>
public sealed class GeoDistanceTests
{
    private static readonly Coordinate Oslo = new(59.9139, 10.7522);
    private static readonly Coordinate Bergen = new(60.3913, 5.3221);

    [Fact]
    public void DistanceInKm_WhenPointsAreTheSame_ReturnsZero()
    {
        var distance = GeoDistance.DistanceInKm(Oslo, Oslo);

        Assert.Equal(0, distance, precision: 10);
    }

    [Fact]
    public void DistanceInKm_IsSymmetric()
    {
        var firstToSecond = GeoDistance.DistanceInKm(Oslo, Bergen);
        var secondToFirst = GeoDistance.DistanceInKm(Bergen, Oslo);

        Assert.Equal(firstToSecond, secondToFirst, precision: 10);
    }

    [Fact]
    public void DistanceInKm_ReturnsExpectedDistanceBetweenOsloAndBergen()
    {
        var distance = GeoDistance.DistanceInKm(Oslo, Bergen);

        Assert.InRange(distance, 305, 306);
    }

    [Fact]
    public void DistanceInKm_ReturnsHalfEarthCircumferenceForAntipodalPoints()
    {
        var distance = GeoDistance.DistanceInKm(new Coordinate(0, 0), new Coordinate(0, 180));

        Assert.InRange(distance, 20000, 20040);
    }

    [Fact]
    public void DistanceInKm_ReturnsApproximatelyOneDegreeAtTheEquator()
    {
        var distance = GeoDistance.DistanceInKm(new Coordinate(0, 0), new Coordinate(0, 1));

        Assert.InRange(distance, 111, 112);
    }
}