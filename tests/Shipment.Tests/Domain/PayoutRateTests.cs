using Shipment.Domain.Billing;

namespace Shipment.Tests.Domain;

/// <summary>The courier's payout by the vehicle and the distance. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class PayoutRateTests
{
    private static PayoutRate Rate(string vehicle) =>
        PayoutRate.All.Single(r => r.VehicleType == vehicle);

    [Theory]
    [InlineData("bike", 0L, 600L)]
    [InlineData("bike", 1000L, 720L)]
    [InlineData("bike", 3000L, 960L)]
    [InlineData("bike", 1004L, 720L)] // 120.48
    [InlineData("bike", 1005L, 721L)] // 120.6
    [InlineData("car", 2500L, 1200L)]
    [InlineData("car", 1003L, 960L)] // 160.48
    [InlineData("van", 1000L, 1420L)]
    [InlineData("van", 25L, 1206L)] // 5.5 -> 6
    [InlineData("van", 75L, 1217L)] // 16.5 -> 17: half away from zero, as round(numeric) did
    public void The_payout_is_the_base_plus_the_rounded_rate_per_km(
        string vehicle,
        long metres,
        long payout
    ) => Assert.Equal(payout, Rate(vehicle).PayoutFor(metres));
}
