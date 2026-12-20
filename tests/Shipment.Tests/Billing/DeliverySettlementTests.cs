using System.Globalization;
using Npgsql;
using Shipment.Application.Billing;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Domain.Common;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;

namespace Shipment.Tests.Billing;

/// <summary>
/// What a delivery is worth to everyone else: the operator's commission, the courier's payout and tip, and the summaries
/// that add them up (spec 006).
/// </summary>
[Trait("verify", "billing")]
[Collection(ApiCollection.Name)]
public sealed class DeliverySettlementTests(ApiFixture api)
{
    private const long Fee = TestShop.Fee;

    // The summaries count by the operator's day (Europe/Warsaw).
    private static string ThisDay
    {
        get
        {
            var today = OperatorTime
                .Today(DateTimeOffset.UtcNow)
                .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return $"from={today}&to={today}";
        }
    }

    [Fact]
    public async Task The_commission_is_on_the_goods_and_the_payout_by_the_distance()
    {
        var shop = await TestShop.OpenAsync(api, commissionBps: 1500);
        var order = await shop.PackedAsync((await shop.SellsAsync("BREAD", priceMinor: 500), 2));

        await DeliverAsync(shop, order, toPickupM: 1000, toCustomerM: 2000);

        var summary = await order.Ledger.SummaryAsync();
        // 15 % of the packed goods, never of the fee.
        Assert.Equal(150, summary.CommissionMinor);
        Assert.Equal(1000 - 150, summary.PartnerPayableMinor);
        // Bike: 6.00 + 1.20 per km of 3 km.
        Assert.Equal(600 + 360, summary.PayoutMinor);
        Assert.Equal(Fee + 150 - 960, summary.MarginMinor);
        Assert.Equal(3000, (await PayoutAsync(order)).Basis);
    }

    [Theory]
    // 8.00 + 1.60 per km of 2.5 km.
    [InlineData("car", 1, 500, 2000, 1200)]
    // 12.00 + 2.20 * 0.075 = 12.165, rounded half away from zero.
    [InlineData("van", 5, 25, 50, 1217)]
    public async Task The_payout_follows_the_rate_of_the_vehicle(
        string vehicle,
        int nineKiloCrates,
        int toPickupM,
        int toCustomerM,
        long payout
    )
    {
        var shop = await TestShop.OpenAsync(api);
        var crate = await shop.SellsAsync("CRATE", weightG: 9000, sizeClass: SizeClass.M);
        var order = await shop.PackedAsync((crate, nineKiloCrates));

        await DeliverAsync(shop, order, vehicle, toPickupM, toCustomerM);

        var entry = await PayoutAsync(order);
        Assert.Equal(payout, entry.AmountMinor);
        Assert.Equal(toPickupM + toCustomerM, entry.Basis);
    }

    [Fact]
    public async Task The_commission_is_rounded_half_away_from_zero()
    {
        // 15 % of 0.30 = 4.5 grosze -> 5.
        var shop = await TestShop.OpenAsync(api, commissionBps: 1500);
        var order = await shop.PackedAsync((await shop.SellsAsync("GUM", priceMinor: 30), 1));

        await DeliverAsync(shop, order);

        var summary = await order.Ledger.SummaryAsync();
        Assert.Equal(5, summary.CommissionMinor);
        Assert.Equal(25, summary.PartnerPayableMinor);
    }

    [Fact]
    public async Task The_tip_is_charged_as_chosen_and_goes_to_the_courier_in_full()
    {
        // 10 % of 4 x 5.00 ordered = 2.00; one piece short at picking - the tip stays as chosen.
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD", priceMinor: 500);
        var order = await shop.PlaceAsync(shop.Order((bread, 4)) with { TipPercent = 10 });
        await order.PackAsync(3);
        var read = await order.ReadAsync();
        Assert.Equal(10, read.TipPercent);
        Assert.Equal(200, read.TipMinor);
        Assert.Equal(3 * 500 + Fee + 200, read.TotalMinor);

        var courier = await DeliverAsync(shop, order);

        var entries = await order.Ledger.EntriesAsync();
        Assert.Equal(4 * 500 + Fee + 200, entries.Amount(EntryKind.Authorization));
        Assert.Equal(200, entries.Amount(EntryKind.CaptureTip));
        Assert.Equal(500, entries.Amount(EntryKind.Refund));
        var tip = Assert.Single(entries, e => e.Kind == EntryKind.Tip);
        Assert.Equal(200, tip.AmountMinor);
        Assert.Equal(courier.Id, tip.CourierId);
        Assert.Equal(courier.Id, (await PayoutAsync(order)).CourierId);
        var summary = await order.Ledger.SummaryAsync();
        Assert.Equal(3 * 500 + Fee + 200, summary.PaidMinor);
        // The tip passes through: the margin is fee + commission - payout, as without it.
        Assert.Equal(Fee + summary.CommissionMinor - summary.PayoutMinor, summary.MarginMinor);
        var payouts = await shop.Admin.ListAsync<CourierPayoutRow>(
            $"{ApiRoutes.BillingCourierPayouts}?{ThisDay}"
        );
        Assert.Equal(200, Assert.Single(payouts, p => p.CourierId == courier.Id).TipMinor);
    }

    [Fact]
    public async Task A_delivery_reported_again_is_settled_once()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PackedAsync((await shop.SellsAsync("BREAD"), 1));
        await DeliverAsync(shop, order);
        var settled = await order.Ledger.EntriesAsync();
        var shipment = new TestShipment(shop, Assert.Single(await order.ShipmentsAsync()));

        var eventId = Guid.NewGuid();
        await order.Ledger.SettleDeliveryAsync(shipment, eventId);
        await order.Ledger.SettleDeliveryAsync(shipment, eventId);

        Assert.Equal(settled, await order.Ledger.EntriesAsync());
    }

    [Fact]
    public async Task The_summaries_add_up_to_the_ledger()
    {
        var shop = await TestShop.OpenAsync(api, commissionBps: 1500);
        var bread = await shop.SellsAsync("BREAD", priceMinor: 500);
        await DeliverAsync(shop, await shop.PackedAsync((bread, 2)));
        await DeliverAsync(shop, await shop.PackedAsync((bread, 1)));

        var partner = Assert.Single(
            await shop.Admin.ListAsync<PartnerBalanceRow>(
                $"{ApiRoutes.BillingPartnerBalances}?{ThisDay}"
            ),
            p => p.PartnerId == shop.PartnerId
        );
        Assert.Equal(2, partner.Deliveries);
        Assert.Equal(1500, partner.GoodsMinor);
        Assert.Equal(150 + 75, partner.CommissionMinor);
        Assert.Equal(1500 - 225, partner.PayableMinor);

        var ledger = await api.ScalarAsync<long>(
            "SELECT coalesce(sum(amount_minor), 0)::bigint FROM billing.entries WHERE kind = 'payout' "
                + "AND (booked_at AT TIME ZONE 'Europe/Warsaw')::date = (now() AT TIME ZONE 'Europe/Warsaw')::date"
        );
        var day = Assert.Single(
            await shop.Admin.ListAsync<DailySummaryRow>(
                $"{ApiRoutes.BillingDailySummary}?{ThisDay}"
            )
        );
        Assert.Equal(ledger, day.PayoutMinor);
        var couriers = await shop.Admin.ListAsync<CourierPayoutRow>(
            $"{ApiRoutes.BillingCourierPayouts}?{ThisDay}"
        );
        Assert.Equal(ledger, couriers.Sum(c => c.PayoutMinor));
    }

    [Fact]
    public async Task The_ledger_is_append_only()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync((await shop.SellsAsync("BREAD"), 1));
        await order.Ledger.AuthorizeAsync();

        // Even the superuser: the trigger refuses, whatever the grants say.
        var update = await Assert.ThrowsAsync<PostgresException>(() =>
            api.ExecuteAsync(
                $"UPDATE billing.entries SET amount_minor = 1 WHERE order_id = '{order.Id}'"
            )
        );
        Assert.Contains("append-only", update.MessageText);
        var delete = await Assert.ThrowsAsync<PostgresException>(() =>
            api.ExecuteAsync($"DELETE FROM billing.entries WHERE order_id = '{order.Id}'")
        );
        Assert.Contains("append-only", delete.MessageText);
    }

    /// <summary>
    /// A packed order authorized, settled and delivered by a new courier over legs of the given length; the courier.
    /// </summary>
    private static async Task<TestCourier> DeliverAsync(
        TestShop shop,
        TestOrder order,
        string vehicle = "bike",
        int toPickupM = 500,
        int toCustomerM = 500
    )
    {
        await order.Ledger.AuthorizeAsync();
        await order.Ledger.SettleAsync();
        var shipment = await order.ShipAsync();
        Assert.Equal(vehicle, shipment.Created.RequiredVehicle);
        var courier = await TestCourier.ReadyAsync(shop.Admin, vehicle);
        await shipment.AssignAsync(courier);
        await shipment.RouteAsync(courier, toPickupM, toCustomerM);
        await shipment.DeliverAsync();
        await order.Ledger.SettleDeliveryAsync(shipment);
        return courier;
    }

    private static async Task<EntryRow> PayoutAsync(TestOrder order) =>
        Assert.Single(await order.Ledger.EntriesAsync(), e => e.Kind == EntryKind.Payout);
}
