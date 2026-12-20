using Shipment.Application.Compliance;
using Shipment.Application.Dispatch;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Domain.Compliance;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Compliance;

/// <summary>Clearance: which documents a courier needs, when they count and what an uncleared one may do (spec 002).</summary>
[Trait("verify", "compliance")]
[Collection(ApiCollection.Name)]
public sealed class ClearanceTests(ApiFixture api)
{
    // Documents count by the operator's day (Europe/Warsaw).
    private static DateOnly Today => OperatorTime.Today(DateTimeOffset.UtcNow);

    [Fact]
    public async Task A_car_courier_needs_a_verified_id_licence_and_insurance()
    {
        var courier = await AddAsync("car");
        var none = await courier.ClearanceAsync();
        Assert.False(none.Cleared);
        Assert.Equal(
            ["Driving licence missing", "ID card missing", "Vehicle insurance missing"],
            none.Reasons.Order()
        );

        await courier.HasAsync(DocumentKind.IdCard);
        await courier.HasAsync(DocumentKind.DrivingLicence);
        Assert.False((await courier.ClearanceAsync()).Cleared);
        await courier.HasAsync(DocumentKind.VehicleInsurance);

        Assert.True((await courier.ClearanceAsync()).Cleared);
    }

    [Fact]
    public async Task A_bike_courier_needs_only_an_id()
    {
        var courier = await AddAsync();
        await courier.HasAsync(DocumentKind.IdCard);

        Assert.True((await courier.ClearanceAsync()).Cleared);

        // An expired document that no vehicle needs does not block.
        await courier.HasAsync(DocumentKind.FoodHygiene, validUntil: Today.AddDays(-10));
        var clearance = await courier.ClearanceAsync();
        Assert.True(clearance.Cleared);
        Assert.Empty(clearance.Reasons);
    }

    [Fact]
    public async Task An_expired_document_blocks_until_it_is_renewed()
    {
        var courier = await AddAsync();
        await courier.HasAsync(DocumentKind.IdCard, validUntil: Today.AddDays(-2));
        Assert.Equal(DocumentState.Expired, (await courier.DocumentAsync()).State);
        var blocked = await courier.ClearanceAsync();
        Assert.False(blocked.Cleared);
        Assert.Equal(["ID card expired"], blocked.Reasons);

        await courier.HasAsync(DocumentKind.IdCard, validUntil: Today.AddDays(10));

        var clearance = await courier.ClearanceAsync();
        Assert.True(clearance.Cleared);
        Assert.True(clearance.ExpiringSoon);
        var expiring = await courier.Admin.ListAsync<DocumentRow>(
            $"{ApiRoutes.CourierDocuments}?courierId={courier.Id}&state=expiring"
        );
        Assert.Equal(DocumentState.Expiring, Assert.Single(expiring).State);
    }

    [Fact]
    public async Task A_document_still_clears_on_its_last_day()
    {
        var courier = await AddAsync();
        await courier.HasAsync(DocumentKind.IdCard, validUntil: Today);

        var document = await courier.DocumentAsync();
        Assert.Equal(DocumentState.Expiring, document.State);
        Assert.Equal(0, document.DaysLeft);
        var clearance = await courier.ClearanceAsync();
        Assert.True(clearance.Cleared);
        Assert.True(clearance.ExpiringSoon);
    }

    [Fact]
    public async Task A_car_courier_with_expired_insurance_is_blocked_and_the_next_expiry_is_ahead()
    {
        var courier = await AddAsync("car");
        await courier.HasAsync(DocumentKind.IdCard, validUntil: Today.AddYears(1));
        await courier.HasAsync(DocumentKind.DrivingLicence, validUntil: Today.AddYears(1));
        await courier.HasAsync(DocumentKind.VehicleInsurance, validUntil: Today.AddDays(-1));

        var clearance = await courier.ClearanceAsync();

        Assert.False(clearance.Cleared);
        Assert.Equal(["Vehicle insurance expired"], clearance.Reasons);
        Assert.Equal(Today.AddYears(1), clearance.NextExpiry);
    }

    [Fact]
    public async Task An_uncleared_courier_may_start_a_shift_but_cannot_be_assigned()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        var courier = await TestCourier.AddAsync(shop.Admin);
        await courier.HasAsync(DocumentKind.IdCard, validUntil: Today.AddDays(-1));

        await courier.StartShiftAsync();

        Assert.DoesNotContain(courier.Id, await shipment.ProposedCouriersAsync());
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.ShipmentAssign.With(shipment.Id),
            new AssignCourier.Request(courier.Id, shipment.RowVersion),
            Conflict,
            "The courier cannot take this shipment now"
        );
        Assert.Equal(ShiftStatus.Available, await courier.ShiftAsync());
    }

    private async Task<TestCourier> AddAsync(string vehicle = "bike") =>
        await TestCourier.AddAsync(await api.AsAsync(ApiFixture.Admin), vehicle);
}
