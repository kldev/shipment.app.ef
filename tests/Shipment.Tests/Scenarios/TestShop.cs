using Shipment.Application.Catalog;
using Shipment.Application.Http;
using Shipment.Application.Ordering;
using Shipment.Domain.Common;
using Shipment.Tests.Support;

namespace Shipment.Tests.Scenarios;

/// <summary>
/// A partner of its own with an open pickup point in Kazimierz, and a customer about 2.3 km away. It sells nothing until
/// the test says what: the price, the weight and the 18+ that matter stay in the test.
/// </summary>
internal sealed record TestShop(
    ApiFixture Api,
    HttpClient Admin,
    Guid PartnerId,
    string PartnerCode,
    Guid PointId,
    TestCustomer Customer
)
{
    /// <summary>The delivery fee to the customer's address: the second band.</summary>
    public const long Fee = 899;

    public static async Task<TestShop> OpenAsync(ApiFixture api, int commissionBps = 1500)
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var partner = Valid.Partner() with { CommissionBps = commissionBps };
        await admin.PostAsync(ApiRoutes.Partners, partner);
        var point = Valid.PickupPoint(partner.Id);
        await admin.PostAsync(ApiRoutes.PickupPoints, point);
        var customer = await TestCustomer.CreateAsync(admin);
        return new TestShop(api, admin, partner.Id, partner.Code, point.Id, customer);
    }

    /// <summary>A new product of the partner, listed; its id.</summary>
    public async Task<Guid> SellsAsync(
        string sku,
        long priceMinor = 500,
        int weightG = 600,
        SizeClass sizeClass = SizeClass.S,
        bool ageRestricted = false
    )
    {
        var product = Valid.Product(PartnerId) with
        {
            Sku = sku,
            Name = sku,
            PriceMinor = priceMinor,
            WeightG = weightG,
            SizeClass = sizeClass,
            AgeRestricted = ageRestricted,
        };
        await Admin.PostAsync(ApiRoutes.Products, product);
        return product.Id;
    }

    /// <summary>One product as the list shows it (there is no GET of a single product).</summary>
    public async Task<ProductRow> ProductAsync(Guid id) =>
        Assert.Single(
            await Admin.ListAsync<ProductRow>($"{ApiRoutes.Products}?partnerId={PartnerId}"),
            p => p.Id == id
        );

    /// <summary>The order the customer would place, for a test that sends or changes the body itself.</summary>
    public PlaceOrder.Command Order(params (Guid ProductId, int Quantity)[] lines) =>
        new(
            Guid.CreateVersion7(),
            Customer.Id,
            Customer.AddressId,
            PointId,
            lines.Select(l => new PlaceOrder.Line(l.ProductId, l.Quantity)).ToList()
        );

    public Task<TestOrder> PlaceAsync(params (Guid ProductId, int Quantity)[] lines) =>
        PlaceAsync(Order(lines));

    public async Task<TestOrder> PlaceAsync(PlaceOrder.Command order)
    {
        var placed = await Admin.PostAsync<PlacedOrder>(ApiRoutes.Orders, order);
        return new TestOrder(this, order.Id, placed);
    }

    /// <summary>An order placed and packed in full.</summary>
    public async Task<TestOrder> PackedAsync(params (Guid ProductId, int Quantity)[] lines)
    {
        var order = await PlaceAsync(lines);
        await order.PackAsync([.. lines.Select(l => l.Quantity)]);
        return order;
    }

    /// <summary>The shipment of a small packed order, for a test that does not care what is in the bag.</summary>
    public async Task<TestShipment> ShipmentAsync()
    {
        var product = await SellsAsync($"BAG-{Guid.NewGuid():N}"[..20]);
        return await (await PackedAsync((product, 1))).ShipAsync();
    }
}
