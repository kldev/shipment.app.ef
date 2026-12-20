using Shipment.Application.Dispatch;
using Shipment.Application.Http;
using Shipment.Domain.Dispatch;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Dispatch;

/// <summary>The list of shipments and its filters (spec 004).</summary>
[Trait("verify", "dispatch")]
[Collection(ApiCollection.Name)]
public sealed class ShipmentListTests(ApiFixture api)
{
    [Fact]
    public async Task Shipments_are_filtered_by_their_status_and_courier()
    {
        var shop = await TestShop.OpenAsync(api);
        var shipment = await shop.ShipmentAsync();
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        await shipment.AssignAsync(courier);

        var assigned = await ListAsync("status=courier_assigned");
        Assert.Contains(assigned, s => s.Id == shipment.Id);
        Assert.All(assigned, s => Assert.Equal(ShipmentStatus.CourierAssigned, s.Status));
        var couriers = await ListAsync($"status=courier_assigned&courierId={courier.Id}");
        Assert.Equal(shipment.Id, Assert.Single(couriers).Id);
        Assert.Empty(await ListAsync($"status=available&courierId={courier.Id}"));

        Task<List<ShipmentRow>> ListAsync(string filter) =>
            shop.Admin.ListAsync<ShipmentRow>($"{ApiRoutes.Shipments}?{filter}");
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("CourierAssigned")]
    [InlineData("courier assigned")]
    public async Task A_status_that_is_not_a_wire_name_is_a_bad_request(string status)
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        Assert.Equal(
            BadRequest,
            await admin.StatusAsync($"{ApiRoutes.Shipments}?status={Uri.EscapeDataString(status)}")
        );
    }
}
