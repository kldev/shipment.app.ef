using Shipment.Application.Carriers;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Carriers;

/// <summary>Couriers and their vehicles (spec 002).</summary>
[Trait("verify", "carriers")]
[Collection(ApiCollection.Name)]
public sealed class CourierTests(ApiFixture api)
{
    private const string EmailTaken = "Another courier already uses this e-mail";
    private const string PlateNeeded = "needs its registration plate";

    private static readonly Cases<(CreateCourier.Command Body, string Message)> Refused = new()
    {
        ["no id"] = (Valid.Courier() with { Id = Guid.Empty }, "Courier id is required"),
        ["no name"] = (Valid.Courier() with { DisplayName = " " }, "Courier name is required"),
        ["an e-mail that is none"] = (
            Valid.Courier() with
            {
                Email = "nope",
            },
            "Enter a valid e-mail address"
        ),
        ["a phone in words"] = (
            Valid.Courier() with
            {
                Phone = "call me",
            },
            "Phone may contain digits"
        ),
        ["an unknown vehicle"] = (
            Valid.Courier() with
            {
                VehicleType = "scooter",
            },
            "Vehicle must be a bike, a car or a van"
        ),
        ["a car without a plate"] = (Valid.Courier() with { VehicleType = "car" }, PlateNeeded),
        ["a van with a blank plate"] = (
            Valid.Courier() with
            {
                VehicleType = "van",
                VehiclePlate = "  ",
            },
            PlateNeeded
        ),
    };

    public static TheoryData<string> RefusedNames => Refused.Names;

    [Fact]
    public async Task Vehicle_types_carry_their_limits()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        var types = await admin.ListAsync<VehicleTypeRow>(ApiRoutes.VehicleTypes);

        Assert.Equal(["bike", "car", "van"], types.OrderBy(t => t.SortOrder).Select(t => t.Code));
        var bike = types.Single(t => t.Code == "bike");
        Assert.Equal(8000, bike.MaxLoadG);
        Assert.Equal(SizeClass.M, bike.MaxSizeClass);
        Assert.False(bike.NeedsLicence);
    }

    [Fact]
    public async Task A_new_courier_is_offline_and_the_plate_is_stored_without_spaces()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var courier = Valid.Courier() with { VehicleType = "car", VehiclePlate = "KR 1234A" };

        var created = await admin.PostAsync(ApiRoutes.Couriers, courier);

        var read = await ReadAsync(admin, courier.Id);
        Assert.Equal("KR1234A", read.VehiclePlate);
        Assert.Equal(ShiftStatus.Offline, read.ShiftStatus);
        Assert.Equal("Car", read.VehicleName);
        // The same create again answers the same, however the plate is written.
        Assert.Equal(
            created,
            await admin.PostAsync(ApiRoutes.Couriers, courier with { VehiclePlate = "kr 1234a" })
        );
        await admin.PostRefusedAsync(
            ApiRoutes.Couriers,
            courier with
            {
                VehicleType = "van",
            },
            Conflict,
            "already used by another courier"
        );
    }

    [Fact]
    public async Task The_plate_of_a_bike_is_dropped()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var bike = Valid.Courier() with { VehiclePlate = "KR 1" };

        await admin.PostAsync(ApiRoutes.Couriers, bike);

        Assert.Null((await ReadAsync(admin, bike.Id)).VehiclePlate);
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task A_courier_is_refused_with(string mistake)
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var (body, message) = Refused[mistake];

        await admin.PostRefusedAsync(ApiRoutes.Couriers, body, BadRequest, message);
    }

    [Fact]
    public async Task An_email_belongs_to_one_courier_whatever_its_case_also_on_edit()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var first = Valid.Courier();
        await admin.PostAsync(
            ApiRoutes.Couriers,
            first with
            {
                Email = first.Email.ToUpperInvariant(),
            }
        );
        Assert.Equal(first.Email, (await ReadAsync(admin, first.Id)).Email);

        await admin.PostRefusedAsync(
            ApiRoutes.Couriers,
            Valid.Courier() with
            {
                Email = first.Email,
            },
            Conflict,
            EmailTaken
        );
        var second = await (await TestCourier.AddAsync(admin)).ReadAsync();
        await admin.PutRefusedAsync(
            ApiRoutes.Courier.With(second.Id),
            second.Edit() with
            {
                Email = first.Email,
            },
            Conflict,
            EmailTaken
        );
    }

    [Fact]
    public async Task A_bike_is_changed_for_a_car_only_with_a_plate()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var courier = await (await TestCourier.AddAsync(admin)).ReadAsync();
        var route = ApiRoutes.Courier.With(courier.Id);
        var car = courier.Edit() with { VehicleType = "car" };

        await admin.PutRefusedAsync(route, car, BadRequest, PlateNeeded);
        var version = await admin.PutAsync(route, car with { VehiclePlate = "kr 77 aa" });

        Assert.NotEqual(courier.RowVersion, version);
        Assert.Equal("KR77AA", (await ReadAsync(admin, courier.Id)).VehiclePlate);
        await admin.PutRefusedAsync(
            route,
            courier.Edit() with
            {
                DisplayName = "Someone",
            },
            Conflict,
            "was changed by someone else"
        );
    }

    [Fact]
    public async Task An_edit_that_changes_nothing_keeps_the_version()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var courier = await (await TestCourier.AddAsync(admin)).ReadAsync();

        Assert.Equal(
            courier.RowVersion,
            await admin.PutAsync(ApiRoutes.Courier.With(courier.Id), courier.Edit())
        );
    }

    [Fact]
    public async Task An_unknown_courier_is_not_found()
    {
        const string message = "Courier not found";
        var admin = await api.AsAsync(ApiFixture.Admin);
        var courier = await (await TestCourier.AddAsync(admin)).ReadAsync();
        var unknown = Guid.CreateVersion7();

        Assert.Equal(NotFound, await admin.StatusAsync(ApiRoutes.Courier.With(unknown)));
        await admin.PutRefusedAsync(
            ApiRoutes.Courier.With(unknown),
            courier.Edit(),
            NotFound,
            message
        );
        await admin.PutRefusedAsync(
            ApiRoutes.CourierPosition.With(unknown),
            new SetCourierPosition.Request(50m, 19m),
            NotFound,
            message
        );
        foreach (var shift in new[] { ApiRoutes.CourierShiftStart, ApiRoutes.CourierShiftEnd })
            await admin.PostRefusedAsync(
                shift.With(unknown),
                new VersionOf(RowVersion: 1),
                NotFound,
                message
            );
    }

    private static Task<CourierRow> ReadAsync(HttpClient admin, Guid id) =>
        admin.ReadAsync<CourierRow>(ApiRoutes.Courier.With(id));
}
