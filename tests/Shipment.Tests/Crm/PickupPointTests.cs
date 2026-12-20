using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Domain.Crm;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Crm;

/// <summary>Pickup points: their partner, place and hours (spec 001).</summary>
[Trait("verify", "crm")]
[Collection(ApiCollection.Name)]
public sealed class PickupPointTests(ApiFixture api)
{
    private static readonly Cases<(
        Func<CreatePickupPoint.Command, CreatePickupPoint.Command> Change,
        string Message
    )> Refused = new()
    {
        ["no id"] = (p => p with { Id = Guid.Empty }, "Pickup point id is required"),
        ["no name"] = (p => p with { Name = " " }, "Pickup point name is required"),
        ["no street"] = (
            p => p with { AddressLine = " " },
            "Street, city and postcode are required"
        ),
        ["a place off the map"] = (p => p with { Latitude = 91m }, "Pick the place on the map"),
        ["hours that end before they start"] = (
            p => p with { OpensMinute = 1320, ClosesMinute = 480 },
            "it must open before it closes"
        ),
    };

    public static TheoryData<string> RefusedNames => Refused.Names;

    [Fact]
    public async Task The_same_create_again_answers_the_same_version()
    {
        var (admin, partnerId) = await PartnerAsync();
        var point = Valid.PickupPoint(partnerId);

        var created = await admin.PostAsync(ApiRoutes.PickupPoints, point);

        Assert.Equal(created, await admin.PostAsync(ApiRoutes.PickupPoints, point));
        await admin.PostRefusedAsync(
            ApiRoutes.PickupPoints,
            point with
            {
                Latitude = 50.1m,
            },
            Conflict,
            "already used by another pickup point"
        );
    }

    [Fact]
    public async Task A_point_is_listed_with_its_place_and_its_partner()
    {
        var (admin, partnerId) = await PartnerAsync();
        await admin.PostAsync(ApiRoutes.PickupPoints, Valid.PickupPoint(partnerId));

        var point = Assert.Single(
            await admin.ListAsync<PickupPointRow>($"{ApiRoutes.PickupPoints}?partnerId={partnerId}")
        );

        Assert.Equal(Valid.PointLatitude, point.Latitude);
        Assert.Equal("Test Grocer", point.PartnerName);
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task A_pickup_point_is_refused_with(string mistake)
    {
        var (admin, partnerId) = await PartnerAsync();
        var (change, message) = Refused[mistake];

        await admin.PostRefusedAsync(
            ApiRoutes.PickupPoints,
            change(Valid.PickupPoint(partnerId)),
            BadRequest,
            message
        );
    }

    [Fact]
    public async Task An_edit_follows_the_same_rules()
    {
        var (admin, point) = await CreateAsync();
        var route = ApiRoutes.PickupPoint.With(point.Id);

        await admin.PutRefusedAsync(
            route,
            point.Edit() with
            {
                OpensMinute = 1320,
                ClosesMinute = 480,
            },
            BadRequest,
            "it must open before it closes"
        );
        var unknownStatus = await admin.PutRawAsync(
            route,
            ApiCalls.JsonWith(point.Edit(), "status", "demolished")
        );
        Assert.Equal(BadRequest, unknownStatus.StatusCode);
    }

    [Fact]
    public async Task An_edit_that_changes_nothing_keeps_the_version()
    {
        var (admin, point) = await CreateAsync();

        Assert.Equal(
            point.RowVersion,
            await admin.PutAsync(ApiRoutes.PickupPoint.With(point.Id), point.Edit())
        );
    }

    [Fact]
    public async Task A_closed_point_is_not_open_and_not_counted_for_its_partner()
    {
        var (admin, point) = await CreateAsync();
        var route = ApiRoutes.PickupPoint.With(point.Id);

        var version = await admin.PutAsync(
            route,
            point.Edit() with
            {
                Status = PickupPointStatus.Closed,
            }
        );

        Assert.NotEqual(point.RowVersion, version);
        var closed = await admin.ReadAsync<PickupPointRow>(route);
        Assert.Equal(PickupPointStatus.Closed, closed.Status);
        Assert.False(closed.IsOpenNow);
        var partner = await admin.ReadAsync<PartnerRow>(ApiRoutes.Partner.With(point.PartnerId));
        Assert.Equal(0, partner.ActivePickupPoints);
    }

    [Fact]
    public async Task An_edit_with_a_stale_version_is_a_conflict()
    {
        var (admin, point) = await CreateAsync();
        var route = ApiRoutes.PickupPoint.With(point.Id);
        await admin.PutAsync(route, point.Edit() with { Status = PickupPointStatus.Closed });

        await admin.PutRefusedAsync(route, point.Edit(), Conflict, "was changed by someone else");
    }

    [Fact]
    public async Task An_unknown_partner_or_point_is_not_found()
    {
        var (admin, point) = await CreateAsync();

        await admin.PostRefusedAsync(
            ApiRoutes.PickupPoints,
            Valid.PickupPoint(partnerId: Guid.CreateVersion7()),
            NotFound,
            "Partner not found"
        );
        await admin.PutRefusedAsync(
            ApiRoutes.PickupPoint.With(Guid.CreateVersion7()),
            point.Edit(),
            NotFound,
            "Pickup point not found"
        );
    }

    private async Task<(HttpClient Admin, Guid PartnerId)> PartnerAsync()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var partner = Valid.Partner();
        await admin.PostAsync(ApiRoutes.Partners, partner);
        return (admin, partner.Id);
    }

    private async Task<(HttpClient Admin, PickupPointRow Point)> CreateAsync()
    {
        var (admin, partnerId) = await PartnerAsync();
        var point = Valid.PickupPoint(partnerId);
        await admin.PostAsync(ApiRoutes.PickupPoints, point);
        return (admin, await admin.ReadAsync<PickupPointRow>(ApiRoutes.PickupPoint.With(point.Id)));
    }
}
