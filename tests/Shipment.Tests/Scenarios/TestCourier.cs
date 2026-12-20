using System.Text.Json;
using Shipment.Application.Carriers;
using Shipment.Application.Compliance;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Domain.Compliance;
using Shipment.Tests.Support;

namespace Shipment.Tests.Scenarios;

/// <summary>A courier with a vehicle: just added (offline, no documents), or ready to take a shipment.</summary>
internal sealed record TestCourier(HttpClient Admin, Guid Id, string Vehicle)
{
    /// <summary>Added by the admin: offline, without documents.</summary>
    public static async Task<TestCourier> AddAsync(HttpClient admin, string vehicle = "bike")
    {
        var courier = Valid.Courier() with
        {
            VehicleType = vehicle,
            VehiclePlate = vehicle == "bike" ? null : "KR 1234",
        };
        await admin.PostAsync(ApiRoutes.Couriers, courier);
        return new TestCourier(admin, courier.Id, vehicle);
    }

    /// <summary>On shift, at the pickup point unless the test says where, with every document the vehicle needs.</summary>
    public static async Task<TestCourier> ReadyAsync(
        HttpClient admin,
        string vehicle = "bike",
        decimal latitude = Valid.PointLatitude,
        decimal longitude = Valid.PointLongitude
    )
    {
        var courier = await AddAsync(admin, vehicle);
        foreach (var kind in courier.NeededDocuments)
            await courier.HasAsync(kind);
        await courier.StartShiftAsync(latitude, longitude);
        return courier;
    }

    private IReadOnlyList<DocumentKind> NeededDocuments =>
        Vehicle == "bike"
            ? [DocumentKind.IdCard]
            : [DocumentKind.IdCard, DocumentKind.DrivingLicence, DocumentKind.VehicleInsurance];

    public Task<CourierRow> ReadAsync() => Admin.ReadAsync<CourierRow>(ApiRoutes.Courier.With(Id));

    public async Task<ShiftStatus> ShiftAsync() => (await ReadAsync()).ShiftStatus;

    public async Task StartShiftAsync(
        decimal latitude = Valid.PointLatitude,
        decimal longitude = Valid.PointLongitude
    )
    {
        await Admin.PostAsync(
            ApiRoutes.CourierShiftStart.With(Id),
            new VersionOf((await ReadAsync()).RowVersion)
        );
        await Admin.PutAsync(
            ApiRoutes.CourierPosition.With(Id),
            new SetCourierPosition.Request(latitude, longitude)
        );
    }

    public async Task EndShiftAsync() =>
        await Admin.PostAsync(
            ApiRoutes.CourierShiftEnd.With(Id),
            new VersionOf((await ReadAsync()).RowVersion)
        );

    /// <summary>A document recorded and verified; without a date it is valid for another year.</summary>
    public async Task HasAsync(DocumentKind kind, DateOnly? validUntil = null)
    {
        var document = Valid.Document(Id) with { Kind = kind };
        if (validUntil is { } date)
            document = document with { ValidUntil = date };
        await Admin.PostAsync(ApiRoutes.CourierDocuments, document);
        await VerifyAsync(await DocumentAsync(kind));
    }

    public Task<uint> VerifyAsync(DocumentRow document) =>
        Admin.PostAsync(
            ApiRoutes.CourierDocumentVerify.With(document.Id),
            new VersionOf(document.RowVersion)
        );

    public async Task<DocumentRow> DocumentAsync(DocumentKind kind = DocumentKind.IdCard) =>
        Assert.Single(
            await Admin.ListAsync<DocumentRow>(
                $"{ApiRoutes.CourierDocuments}?courierId={Id}&kind={JsonNamingPolicy.SnakeCaseLower.ConvertName(kind.ToString())}"
            )
        );

    public async Task<ClearanceRow> ClearanceAsync() =>
        Assert.Single(
            await Admin.ListAsync<ClearanceRow>($"{ApiRoutes.CourierClearance}?courierId={Id}")
        );
}
