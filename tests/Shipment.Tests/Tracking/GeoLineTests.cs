using Shipment.Geo;

namespace Shipment.Tests.Tracking;

/// <summary>The simulator's step along the line of a leg (spec 005).</summary>
[Trait("verify", "tracking")]
public sealed class GeoLineTests
{
    private const int LegDistanceM = 2000;

    private static readonly GeoPoint Start = new(19.9446, 50.0513);
    private static readonly GeoPoint End = new(19.9377, 50.0706);

    private static readonly GeoLine Line = GeoLine.Parse(
        """{"type":"LineString","coordinates":[[19.9446,50.0513],[19.9400,50.0600],[19.9377,50.0706]]}"""
    );

    [Fact]
    public void A_point_before_the_line_is_its_start_and_one_behind_it_its_end()
    {
        Assert.InRange(Line.LengthM, 2100, 2300);
        Assert.Equal(Start, Line.PointAt(-5));
        Assert.Equal(End, Line.PointAt(Line.LengthM + 100));
    }

    [Fact]
    public void Half_of_the_leg_is_half_of_the_line()
    {
        var (travelled, half) = Line.Step(LegDistanceM, travelledM: 850, stepM: 150);

        Assert.Equal(1000, travelled);
        Assert.InRange(half.Latitude, 50.0513, 50.0706);
        Assert.InRange(
            GeoLine.DistanceM(Start, half),
            Line.LengthM / 2 - 400,
            Line.LengthM / 2 + 400
        );
    }

    [Fact]
    public void The_last_step_ends_at_the_customer()
    {
        var (travelled, point) = Line.Step(LegDistanceM, travelledM: 1950, stepM: 150);

        Assert.Equal(LegDistanceM, travelled);
        Assert.Equal(End, point);
    }

    [Fact]
    public void A_straight_line_is_the_same_after_a_round_trip_through_geojson()
    {
        var straight = GeoLine.Straight(Start, End);

        Assert.Equal(2, straight.Points.Count);
        Assert.Equal(straight.LengthM, GeoLine.Parse(straight.ToGeoJson()).LengthM, 3);
    }
}
