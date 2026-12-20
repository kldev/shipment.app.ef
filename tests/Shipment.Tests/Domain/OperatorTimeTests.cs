using System.Globalization;
using Shipment.Domain.Common;

namespace Shipment.Tests.Domain;

/// <summary>The operator's day and wall clock: Europe/Warsaw, also when the clock changes. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class OperatorTimeTests
{
    [Theory]
    // Winter (UTC+1): 22:59 UTC is still the same day, 23:00 UTC the next one.
    [InlineData("2026-01-15T22:59:00Z", "2026-01-15")]
    [InlineData("2026-01-15T23:00:00Z", "2026-01-16")]
    // Summer (UTC+2): 21:59 UTC is still the same day, 22:00 UTC the next one.
    [InlineData("2026-07-15T21:59:00Z", "2026-07-15")]
    [InlineData("2026-07-15T22:00:00Z", "2026-07-16")]
    // The nights of the clock changes (29 March and 25 October 2026).
    [InlineData("2026-03-28T23:00:00Z", "2026-03-29")]
    [InlineData("2026-03-29T21:59:00Z", "2026-03-29")]
    [InlineData("2026-03-29T22:00:00Z", "2026-03-30")]
    [InlineData("2026-10-24T22:00:00Z", "2026-10-25")]
    [InlineData("2026-10-25T22:59:00Z", "2026-10-25")]
    [InlineData("2026-10-25T23:00:00Z", "2026-10-26")]
    public void The_operators_day_follows_warsaw_including_the_clock_changes(
        string instant,
        string day
    ) =>
        Assert.Equal(
            DateOnly.Parse(day, CultureInfo.InvariantCulture),
            OperatorTime.Today(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture))
        );

    [Fact]
    public void A_day_starts_at_warsaw_midnight_and_the_dst_days_are_23_and_25_hours_long()
    {
        Assert.Equal(
            new DateTimeOffset(2026, 1, 14, 23, 0, 0, TimeSpan.Zero),
            OperatorTime.StartOf(new DateOnly(2026, 1, 15))
        );
        Assert.Equal(
            new DateTimeOffset(2026, 7, 14, 22, 0, 0, TimeSpan.Zero),
            OperatorTime.StartOf(new DateOnly(2026, 7, 15))
        );
        // Spring forward: 29 March has 23 hours.
        Assert.Equal(
            TimeSpan.FromHours(23),
            OperatorTime.StartOf(new DateOnly(2026, 3, 30))
                - OperatorTime.StartOf(new DateOnly(2026, 3, 29))
        );
        // Fall back: 25 October has 25 hours.
        Assert.Equal(
            TimeSpan.FromHours(25),
            OperatorTime.StartOf(new DateOnly(2026, 10, 26))
                - OperatorTime.StartOf(new DateOnly(2026, 10, 25))
        );
        // The start of a day is that day.
        foreach (var day in new[] { new DateOnly(2026, 3, 29), new DateOnly(2026, 10, 25) })
            Assert.Equal(day, OperatorTime.Today(OperatorTime.StartOf(day)));
    }

    [Theory]
    [InlineData("2026-01-15T23:00:00Z", 0)]
    [InlineData("2026-01-15T07:30:00Z", 510)]
    [InlineData("2026-07-15T06:30:00Z", 510)]
    // 01:30 UTC on 29 March is 03:30 summer time.
    [InlineData("2026-03-29T01:30:00Z", 210)]
    // 02:30 happens twice on 25 October.
    [InlineData("2026-10-25T00:30:00Z", 150)]
    [InlineData("2026-10-25T01:30:00Z", 150)]
    public void The_minute_of_the_day_is_the_warsaw_wall_clock(string instant, int minute) =>
        Assert.Equal(
            minute,
            OperatorTime.MinuteOfDay(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture))
        );
}
