using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Application.Ordering;
using Shipment.Domain.Ordering;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;

namespace Shipment.Tests.Ordering;

/// <summary>The history of finished pickings (spec 003).</summary>
[Trait("verify", "ordering")]
[Collection(ApiCollection.Name)]
public sealed class PickingHistoryTests(ApiFixture api)
{
    [Fact]
    public async Task A_row_says_who_packed_and_what_was_missing()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync(
            (await shop.SellsAsync("BREAD", priceMinor: 899), 2),
            (await shop.SellsAsync("MILK", priceMinor: 389), 3)
        );
        await order.PackAsync(2, 1);

        var row = Assert.Single((await HistoryAsync(shop)).Items);

        Assert.Equal(order.Id, row.Id);
        Assert.Equal(OrderStatus.Ready, row.Status);
        Assert.Equal(ApiFixture.AdminId, row.PickedBy);
        Assert.False(string.IsNullOrEmpty(row.PickedByName));
        Assert.Equal(2, row.LineCount);
        Assert.Equal(5, row.ItemCount);
        Assert.Equal(3, row.ItemsPicked);
        Assert.Equal(2, row.ItemsMissing);
        Assert.Equal(1, row.MissingLineCount);
        Assert.True(row.HasMissing);
        Assert.Equal(2 * 899 + 3 * 389, row.GoodsOrderedMinor);
        Assert.Equal(2 * 899 + 389, row.GoodsPickedMinor);
        Assert.True(row.PickingMinutes >= 0);
    }

    [Fact]
    public async Task Only_finished_pickings_are_listed_the_newest_first()
    {
        var shop = await TestShop.OpenAsync(api);
        var milk = await shop.SellsAsync("MILK");
        var partial = await shop.PlaceAsync((milk, 2));
        await partial.PackAsync(1);
        var full = await shop.PlaceAsync((milk, 1));
        await full.PackAsync(1);
        var nothing = await shop.PlaceAsync((milk, 1));
        await nothing.PackAsync(0);
        // Not picked yet, and cancelled before picking.
        await shop.PlaceAsync((milk, 1));
        await (await shop.PlaceAsync((milk, 1))).CancelAsync("Customer changed their mind");

        var all = await HistoryAsync(shop);
        Assert.Equal([nothing.Id, full.Id, partial.Id], all.Items.Select(h => h.Id));
        Assert.False(all.HasMore);
        Assert.Equal(OrderStatus.Cancelled, all.Items[0].Status);
        Assert.Equal(1, all.Items[0].ItemsMissing);

        var withMissing = await HistoryAsync(shop, "&hasMissing=true");
        Assert.Equal([nothing.Id, partial.Id], withMissing.Items.Select(h => h.Id));

        var firstPage = await HistoryAsync(shop, "&take=1");
        Assert.Equal(nothing.Id, Assert.Single(firstPage.Items).Id);
        Assert.True(firstPage.HasMore);

        var tomorrow = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(1).ToString("O"));
        Assert.Empty((await HistoryAsync(shop, $"&from={tomorrow}")).Items);
    }

    private static Task<Slice<PickingHistoryRow>> HistoryAsync(TestShop shop, string filter = "") =>
        shop.Admin.ReadAsync<Slice<PickingHistoryRow>>(
            $"{ApiRoutes.PickingHistory}?pickupPointId={shop.PointId}{filter}"
        );
}
