using Shipment.Domain.Crm;

namespace Shipment.Tests.Domain;

/// <summary>The operator's commission on the goods. Without a database, through the public API of the domain only.</summary>
[Trait("verify", "domain")]
public sealed class CommissionTests
{
    [Theory]
    [InlineData(1500, 10000L, 1500L)]
    [InlineData(0, 10000L, 0L)]
    [InlineData(1500, 0L, 0L)]
    [InlineData(1250, 999L, 125L)] // 124.875
    [InlineData(1500, 1003L, 150L)] // 150.45
    [InlineData(1000, 1005L, 101L)] // 100.5: half away from zero
    public void The_commission_is_the_rounded_share_of_the_goods(
        int bps,
        long goods,
        long commission
    )
    {
        var partner = new Partner(
            Guid.CreateVersion7(),
            "GROCER",
            "Grocer",
            PartnerKind.Grocery,
            bps
        );

        Assert.Equal(commission, partner.CommissionFor(goods));
    }
}
