using Shipment.Domain.Ordering;

namespace Shipment.Tests.Domain;

/// <summary>The delivery fee by the distance. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class DeliveryFeeBandTests
{
    [Theory]
    [InlineData(0, 599L)]
    [InlineData(2000, 599L)]
    [InlineData(2001, 899L)]
    [InlineData(5000, 899L)]
    [InlineData(5001, 1299L)]
    [InlineData(10000, 1299L)]
    [InlineData(10001, 1999L)]
    [InlineData(40000, 1999L)]
    [InlineData(40001, null)]
    [InlineData(400000, null)]
    public void The_fee_is_the_first_band_that_reaches_the_distance(int metres, long? fee) =>
        Assert.Equal(fee, DeliveryFeeBand.FeeFor(DeliveryFeeBand.All, metres));

    [Fact]
    public void The_fee_bands_do_not_depend_on_their_order()
    {
        var reversed = DeliveryFeeBand.All.Reverse().ToList();
        Assert.Equal(599L, DeliveryFeeBand.FeeFor(reversed, 1500));
        Assert.Equal(1299L, DeliveryFeeBand.FeeFor(reversed, 7000));
    }
}
