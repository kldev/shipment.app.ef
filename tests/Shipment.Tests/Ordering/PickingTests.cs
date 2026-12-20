using System.Text.Json.Nodes;
using Shipment.Application.Http;
using Shipment.Application.Ordering;
using Shipment.Domain.Ordering;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Ordering;

/// <summary>Picking: the queue, a decision on every line, and what a missing product changes (spec 003).</summary>
[Trait("verify", "ordering")]
[Collection(ApiCollection.Name)]
public sealed class PickingTests(ApiFixture api)
{
    private const string EveryLineOnce = "Decide every line of the order once";
    private const string WithinTheQuantity =
        "Packed quantity is between 0 and the ordered quantity";

    /// <summary>For an order of two lines: 2 pieces and 1 piece.</summary>
    private static readonly Cases<(LinePick[] Lines, string Message)> Refused = new()
    {
        ["a line left out"] = ([Pick(1, 2)], EveryLineOnce),
        ["a line twice"] = ([Pick(1, 2), Pick(1, 1)], EveryLineOnce),
        ["a line too many"] = ([Pick(1, 2), Pick(2, 1), Pick(3, 1)], EveryLineOnce),
        ["a line the order does not have"] = ([Pick(1, 2), Pick(9, 1)], EveryLineOnce),
        ["more than was ordered"] = ([Pick(1, 3), Pick(2, 1)], WithinTheQuantity),
        ["less than nothing"] = ([Pick(1, -1), Pick(2, 1)], WithinTheQuantity),
    };

    public static TheoryData<string> RefusedNames => Refused.Names;

    [Fact]
    public async Task Only_what_was_packed_is_charged()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync(
            (await shop.SellsAsync("BREAD", priceMinor: 899), 2),
            (await shop.SellsAsync("MILK", priceMinor: 389), 3),
            (await shop.SellsAsync("WINE", priceMinor: 3999, ageRestricted: true), 1)
        );
        Assert.True((await order.ReadAsync()).AgeRestricted);

        Assert.Equal(OrderStatus.Ready, await order.PackAsync(2, 1, 0));

        var read = await order.ReadAsync();
        Assert.Equal(2 * 899 + 389, read.GoodsPickedMinor);
        Assert.Equal(2 * 899 + 389 + TestShop.Fee, read.TotalMinor);
        Assert.Equal(2, read.MissingLines);
        // The wine was missing: no ID check needed for what is left.
        Assert.False(read.AgeRestricted);
    }

    [Fact]
    public async Task The_event_says_what_was_packed_and_what_is_missing()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync(
            (await shop.SellsAsync("BREAD"), 2),
            (await shop.SellsAsync("MILK"), 3),
            (await shop.SellsAsync("WINE"), 1)
        );

        await order.PackAsync(2, 1, 0);

        var picked = JsonNode.Parse(
            await api.ScalarAsync<string>(
                $"SELECT payload::text FROM messaging.outbox_messages WHERE message_type = 'order-picked' AND payload->>'orderId' = '{order.Id}'"
            )
        )!;
        Assert.Equal([(1, 2), (2, 1)], Lines("pickedLines"));
        Assert.Equal([(2, 2), (3, 1)], Lines("missingLines"));

        IEnumerable<(int LineNo, int Quantity)> Lines(string name) =>
            picked[name]!
                .AsArray()
                .Select(l => (l!["lineNo"]!.GetValue<int>(), l["quantity"]!.GetValue<int>()));
    }

    [Fact]
    public async Task A_missing_product_can_be_taken_off_the_catalog()
    {
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD");
        var wine = await shop.SellsAsync("WINE");
        var order = await shop.PlaceAsync((bread, 1), (wine, 1));
        await order.StartPickingAsync();

        await shop.Admin.PostAsync<PickingFinished>(
            ApiRoutes.OrderPickingFinish.With(order.Id),
            new FinishPicking.Request(
                [Pick(1, 1), new LinePick(2, 0, TakeOffCatalog: true)],
                order.RowVersion
            )
        );

        Assert.True((await shop.ProductAsync(bread)).ListedAvailable);
        Assert.False((await shop.ProductAsync(wine)).ListedAvailable);
    }

    [Fact]
    public async Task Nothing_on_the_shelf_cancels_the_order()
    {
        var (_, order) = await OrderAsync();

        Assert.Equal(OrderStatus.Cancelled, await order.PackAsync(0, 0));

        Assert.Equal(Order.NothingAvailable, (await order.ReadAsync()).CancelReason);
        Assert.Equal(0, await order.EventsAsync("order-picked"));
        Assert.Equal(1, await order.EventsAsync("order-cancelled"));
    }

    [Fact]
    public async Task An_order_waits_in_the_queue_until_it_is_packed()
    {
        var (shop, order) = await OrderAsync();
        Assert.Equal([order.Id], await QueueAsync());

        await order.PackAsync(2, 1);

        Assert.Empty(await QueueAsync());

        async Task<IEnumerable<Guid>> QueueAsync() =>
            (
                await shop.Admin.ListAsync<PickingQueueRow>(
                    $"{ApiRoutes.PickingQueue}?pickupPointId={shop.PointId}"
                )
            ).Select(q => q.Id);
    }

    [Fact]
    public async Task Picking_is_started_once_and_with_the_current_version()
    {
        var (shop, order) = await OrderAsync();
        var start = ApiRoutes.OrderPickingStart.With(order.Id);
        var placed = order.RowVersion;

        await order.StartPickingAsync();

        Assert.NotEqual(placed, order.RowVersion);
        // Already picking: a no-op.
        Assert.Equal(
            order.RowVersion,
            await shop.Admin.PostAsync(start, new VersionOf(order.RowVersion))
        );
        await shop.Admin.PostRefusedAsync(
            start,
            new VersionOf(placed),
            Conflict,
            "was changed by someone else"
        );
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task Finishing_is_refused_with(string mistake)
    {
        var (shop, order) = await OrderAsync();
        await order.StartPickingAsync();
        var (lines, message) = Refused[mistake];

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.OrderPickingFinish.With(order.Id),
            new FinishPicking.Request(lines, order.RowVersion),
            BadRequest,
            message
        );

        // Still picking: nothing was charged or announced.
        Assert.Equal(OrderStatus.Picking, (await order.ReadAsync()).Status);
        Assert.Equal(0, await order.EventsAsync("order-picked"));
    }

    [Fact]
    public async Task The_lines_may_come_in_any_order()
    {
        var (shop, order) = await OrderAsync();
        await order.StartPickingAsync();

        var finished = await shop.Admin.PostAsync<PickingFinished>(
            ApiRoutes.OrderPickingFinish.With(order.Id),
            new FinishPicking.Request([Pick(2, 1), Pick(1, 2)], order.RowVersion)
        );

        Assert.Equal(OrderStatus.Ready, finished.Status);
    }

    [Fact]
    public async Task Picking_is_finished_once_after_it_was_started_and_with_the_current_version()
    {
        var (shop, order) = await OrderAsync();
        var placed = order.RowVersion;
        await RefusedAsync(placed, "Start picking the order first");

        await order.StartPickingAsync();
        await RefusedAsync(placed, "was changed by someone else");

        var finished = await shop.Admin.PostAsync<PickingFinished>(
            ApiRoutes.OrderPickingFinish.With(order.Id),
            new FinishPicking.Request(TestOrder.Picks(2, 1), order.RowVersion)
        );
        await RefusedAsync(finished.RowVersion, "Start picking the order first");

        Task RefusedAsync(uint rowVersion, string message) =>
            shop.Admin.PostRefusedAsync(
                ApiRoutes.OrderPickingFinish.With(order.Id),
                new FinishPicking.Request(TestOrder.Picks(2, 1), rowVersion),
                Conflict,
                message
            );
    }

    [Fact]
    public async Task An_unknown_order_is_not_found_and_null_lines_are_a_bad_request()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var finish = ApiRoutes.OrderPickingFinish.With(Guid.CreateVersion7());
        var body = new FinishPicking.Request(TestOrder.Picks(1), RowVersion: 1);

        await admin.PostRefusedAsync(finish, body, NotFound, "Order not found");
        var withoutLines = await admin.PostRawAsync(finish, ApiCalls.JsonWith(body, "lines", null));
        Assert.Equal(BadRequest, withoutLines.StatusCode);
    }

    /// <summary>An order of two lines: 2 pieces and 1 piece.</summary>
    private async Task<(TestShop Shop, TestOrder Order)> OrderAsync()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync(
            (await shop.SellsAsync("BREAD"), 2),
            (await shop.SellsAsync("MILK"), 1)
        );
        return (shop, order);
    }

    private static LinePick Pick(int lineNo, int quantity) =>
        new(lineNo, quantity, TakeOffCatalog: false);
}
