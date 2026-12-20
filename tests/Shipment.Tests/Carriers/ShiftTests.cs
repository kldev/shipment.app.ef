using Shipment.Application.Carriers;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Carriers;

/// <summary>Shifts and positions, and what a courier on a shipment may not change (spec 002).</summary>
[Trait("verify", "carriers")]
[Collection(ApiCollection.Name)]
public sealed class ShiftTests(ApiFixture api)
{
    [Fact]
    public async Task A_courier_on_shift_is_available_at_the_last_position()
    {
        var courier = await AddAsync();

        await courier.StartShiftAsync(50.0617m, 19.9373m);

        var read = await courier.ReadAsync();
        Assert.Equal(ShiftStatus.Available, read.ShiftStatus);
        Assert.Equal(50.0617m, read.LastLatitude);
        Assert.Equal(0, read.PositionAgeMinutes);
        await courier.EndShiftAsync();
        Assert.Equal(ShiftStatus.Offline, await courier.ShiftAsync());
    }

    [Fact]
    public async Task Starting_a_started_shift_and_ending_an_ended_one_change_nothing()
    {
        var courier = await AddAsync();
        var start = ApiRoutes.CourierShiftStart.With(courier.Id);
        var offline = (await courier.ReadAsync()).RowVersion;

        Assert.Equal(
            offline,
            await courier.Admin.PostAsync(
                ApiRoutes.CourierShiftEnd.With(courier.Id),
                new VersionOf(offline)
            )
        );
        Assert.Equal(ShiftStatus.Offline, await courier.ShiftAsync());
        var started = await courier.Admin.PostAsync(start, new VersionOf(offline));
        Assert.NotEqual(offline, started);
        Assert.Equal(started, await courier.Admin.PostAsync(start, new VersionOf(started)));
    }

    [Fact]
    public async Task Ending_a_shift_with_a_stale_version_is_a_conflict()
    {
        var courier = await AddAsync();
        var stale = (await courier.ReadAsync()).RowVersion;
        await courier.StartShiftAsync();

        await courier.Admin.PostRefusedAsync(
            ApiRoutes.CourierShiftEnd.With(courier.Id),
            new VersionOf(stale),
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task A_position_has_no_version_the_latest_one_wins()
    {
        var courier = await AddAsync();
        var route = ApiRoutes.CourierPosition.With(courier.Id);

        await courier.Admin.PutAsync(route, new SetCourierPosition.Request(50.06m, 19.94m));
        var version = await courier.Admin.PutAsync(
            route,
            new SetCourierPosition.Request(50.07m, 19.95m)
        );

        Assert.True(version > 0);
        Assert.Equal(50.07m, (await courier.ReadAsync()).LastLatitude);
        Assert.Equal(
            ApiFixture.AdminId,
            await api.ScalarAsync<Guid>(
                $"SELECT modified_by FROM carriers.couriers WHERE id = '{courier.Id}'"
            )
        );
    }

    [Fact]
    public async Task A_position_off_the_map_is_refused()
    {
        var courier = await AddAsync();

        await courier.Admin.PutRefusedAsync(
            ApiRoutes.CourierPosition.With(courier.Id),
            new SetCourierPosition.Request(95m, 19m),
            BadRequest,
            "Pick the place on the map"
        );
    }

    [Fact]
    public async Task A_courier_on_a_shipment_keeps_the_shift_and_the_vehicle_but_may_change_the_name()
    {
        var shop = await TestShop.OpenAsync(api);
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        await (await shop.ShipmentAsync()).AssignAsync(courier);
        var busy = await courier.ReadAsync();
        Assert.Equal(ShiftStatus.Busy, busy.ShiftStatus);

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.CourierShiftEnd.With(courier.Id),
            new VersionOf(busy.RowVersion),
            Conflict,
            "end the shift after it"
        );
        await shop.Admin.PutRefusedAsync(
            ApiRoutes.Courier.With(courier.Id),
            busy.Edit() with
            {
                VehicleType = "van",
                VehiclePlate = "KR 9",
            },
            Conflict,
            "change the vehicle after it"
        );
        // Starting the shift again does not make a busy courier available.
        var version = await shop.Admin.PostAsync(
            ApiRoutes.CourierShiftStart.With(courier.Id),
            new VersionOf(busy.RowVersion)
        );
        Assert.Equal(ShiftStatus.Busy, await courier.ShiftAsync());
        await shop.Admin.PutAsync(
            ApiRoutes.Courier.With(courier.Id),
            busy.Edit() with
            {
                DisplayName = "Kuba Rider Jr",
                RowVersion = version,
            }
        );
        var renamed = await courier.ReadAsync();
        Assert.NotEqual(busy.RowVersion, renamed.RowVersion);
        Assert.Equal("Kuba Rider Jr", renamed.DisplayName);
        Assert.Equal(ShiftStatus.Busy, renamed.ShiftStatus);
    }

    private async Task<TestCourier> AddAsync() =>
        await TestCourier.AddAsync(await api.AsAsync(ApiFixture.Admin));
}
