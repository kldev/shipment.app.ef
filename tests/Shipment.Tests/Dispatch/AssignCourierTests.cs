using Shipment.Application.Dispatch;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Domain.Compliance;
using Shipment.Domain.Dispatch;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Dispatch;

/// <summary>Who is proposed for a shipment, the assignment and taking the courier off again (spec 004).</summary>
[Trait("verify", "dispatch")]
[Collection(ApiCollection.Name)]
public sealed class AssignCourierTests(ApiFixture api)
{
    private const string CannotTake = "The courier cannot take this shipment now";

    [Fact]
    public async Task Cleared_couriers_on_a_big_enough_vehicle_are_proposed_the_nearest_first()
    {
        var shop = await TestShop.OpenAsync(api);
        var crate = await shop.SellsAsync("CRATE", weightG: 9000, sizeClass: SizeClass.M);
        var shipment = await (await shop.PackedAsync((crate, 1))).ShipAsync();
        Assert.Equal("car", shipment.Created.RequiredVehicle);
        var farVan = await TestCourier.ReadyAsync(shop.Admin, "van", 50.0900m, 19.9800m);
        var nearCar = await TestCourier.ReadyAsync(shop.Admin, "car", 50.0520m, 19.9450m);
        var bike = await TestCourier.ReadyAsync(shop.Admin);
        var uninsured = await TestCourier.AddAsync(shop.Admin, "car");
        await uninsured.HasAsync(DocumentKind.IdCard);
        await uninsured.HasAsync(DocumentKind.DrivingLicence);
        await uninsured.StartShiftAsync();

        var proposed = await shipment.ProposedCouriersAsync();

        Guid[] ours = [nearCar.Id, farVan.Id, bike.Id, uninsured.Id];
        Assert.Equal([nearCar.Id, farVan.Id], proposed.Where(ours.Contains));
        await RefusedAsync(shop, shipment, bike.Id, CannotTake);
    }

    [Fact]
    public async Task An_assigned_courier_is_busy_and_nobody_else_is_proposed()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        var other = await TestCourier.ReadyAsync(shop.Admin);

        await shipment.AssignAsync(courier);

        Assert.Equal(ShiftStatus.Busy, await courier.ShiftAsync());
        Assert.Equal(1, await shipment.EventsAsync("courier-assigned"));
        Assert.Empty(await shipment.ProposedCouriersAsync());
        await RefusedAsync(shop, shipment, other.Id, "already has a courier");
        // Busy now: not for a second shipment either.
        await RefusedAsync(shop, await shop.ShipmentAsync(), courier.Id, CannotTake);
    }

    [Fact]
    public async Task An_assignment_needs_a_known_courier_and_the_current_version()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        var route = ApiRoutes.ShipmentAssign.With(shipment.Id);

        await shop.Admin.PostRefusedAsync(
            route,
            new AssignCourier.Request(Guid.Empty, shipment.RowVersion),
            BadRequest,
            "Choose a courier"
        );
        await shop.Admin.PostRefusedAsync(
            route,
            new AssignCourier.Request(Guid.CreateVersion7(), shipment.RowVersion),
            NotFound,
            "Courier not found"
        );
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.ShipmentAssign.With(Guid.CreateVersion7()),
            new AssignCourier.Request(courier.Id, RowVersion: 1),
            NotFound,
            "Shipment not found"
        );
        await shop.Admin.PostRefusedAsync(
            route,
            new AssignCourier.Request(courier.Id, shipment.RowVersion + 1),
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task An_offline_courier_cannot_be_assigned()
    {
        var shop = await TestShop.OpenAsync(api);
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        await courier.EndShiftAsync();

        await RefusedAsync(shop, await shop.ShipmentAsync(), courier.Id, CannotTake);

        Assert.Equal(ShiftStatus.Offline, await courier.ShiftAsync());
    }

    [Fact]
    public async Task Two_assignments_of_one_courier_at_once_one_wins()
    {
        var shop = await TestShop.OpenAsync(api);
        var first = await shop.ShipmentAsync();
        var second = await shop.ShipmentAsync();
        var courier = await TestCourier.ReadyAsync(shop.Admin);

        var statuses = await ApiCalls.RaceAsync(
            () => AssignAsync(first),
            () => AssignAsync(second)
        );

        Assert.Equal([OK, Conflict], statuses);
        Assert.Equal(ShiftStatus.Busy, await courier.ShiftAsync());
        ShipmentRow[] rows = [await first.ReadAsync(), await second.ReadAsync()];
        Assert.Single(rows, r => r.CourierId == courier.Id);
        Assert.Single(rows, r => r is { CourierId: null, Status: ShipmentStatus.Available });
        Assert.Equal(1, await api.OutboxCountAsync("courier-assigned", "courierId", courier.Id));

        Task<HttpResponseMessage> AssignAsync(TestShipment shipment) =>
            shop.Admin.PostRawAsync(
                ApiRoutes.ShipmentAssign.With(shipment.Id),
                new AssignCourier.Request(courier.Id, shipment.RowVersion)
            );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Until_the_pickup_the_courier_can_be_taken_off(bool atThePickupPoint)
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        await shipment.AssignAsync(courier);
        if (atThePickupPoint)
            await shipment.AdvanceAsync(ShipmentStatus.ArrivedAtPickup);

        await shipment.UnassignAsync();

        var available = await shipment.ReadAsync();
        Assert.Equal(ShipmentStatus.Available, available.Status);
        Assert.Null(available.CourierId);
        Assert.Equal(ShiftStatus.Available, await courier.ShiftAsync());

        // Assigned again, the steps start over, and tracking is asked for a new route.
        await shipment.AssignAsync(courier);
        await shipment.AdvanceAsync(ShipmentStatus.ArrivedAtPickup);
        Assert.Equal(2, await shipment.EventsAsync("courier-assigned"));
    }

    [Fact]
    public async Task Without_a_courier_or_after_the_pickup_there_is_nobody_to_take_off()
    {
        const string message = "has not picked the goods up yet";
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        var route = ApiRoutes.ShipmentUnassign.With(shipment.Id);
        await shop.Admin.PostRefusedAsync(
            route,
            new VersionOf(shipment.RowVersion),
            Conflict,
            message
        );

        await shipment.AssignAsync(await TestCourier.ReadyAsync(shop.Admin));
        await shipment.AdvanceAsync(ShipmentStatus.ArrivedAtPickup, ShipmentStatus.PickedUp);

        await shop.Admin.PostRefusedAsync(
            route,
            new VersionOf(shipment.RowVersion),
            Conflict,
            message
        );
    }

    private static Task RefusedAsync(
        TestShop shop,
        TestShipment shipment,
        Guid courierId,
        string message
    ) =>
        shop.Admin.PostRefusedAsync(
            ApiRoutes.ShipmentAssign.With(shipment.Id),
            new AssignCourier.Request(courierId, shipment.RowVersion),
            Conflict,
            message
        );
}
