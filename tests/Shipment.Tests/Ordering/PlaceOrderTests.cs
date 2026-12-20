using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Application.Ordering;
using Shipment.Domain.Crm;
using Shipment.Domain.Ordering;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Ordering;

/// <summary>Placing an order: prices, the fee of the distance, the tip, and what is refused (spec 003).</summary>
[Trait("verify", "ordering")]
[Collection(ApiCollection.Name)]
public sealed class PlaceOrderTests(ApiFixture api)
{
    private static readonly Cases<(
        Func<PlaceOrder.Command, PlaceOrder.Command> Change,
        string Message
    )> Refused = new()
    {
        ["no id"] = (o => o with { Id = Guid.Empty }, "Order id is required"),
        ["no lines"] = (o => o with { Lines = [] }, "Add at least one product"),
        ["a quantity of 0"] = (o => Quantity(o, 0), "a quantity from 1 to 99"),
        ["a quantity of -1"] = (o => Quantity(o, -1), "a quantity from 1 to 99"),
        ["a quantity of 100"] = (o => Quantity(o, 100), "a quantity from 1 to 99"),
        ["a null line"] = (o => o with { Lines = [null!] }, "Each line needs a product"),
        ["a product twice"] = (
            o => o with { Lines = [o.Lines[0], o.Lines[0]] },
            "Each product only once"
        ),
        ["a tip of 7 %"] = (o => o with { TipPercent = 7 }, "The tip is 0, 5 or 10 percent"),
    };

    public static TheoryData<string> RefusedNames => Refused.Names;

    [Fact]
    public async Task An_order_adds_up_the_goods_and_the_fee_of_the_distance()
    {
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD", priceMinor: 899);
        var milk = await shop.SellsAsync("MILK", priceMinor: 389);

        var order = await shop.PlaceAsync((bread, 2), (milk, 3));

        Assert.StartsWith("ORD-", order.Code);
        Assert.Equal(1, await order.EventsAsync("order-placed"));
        var read = await order.ReadAsync();
        Assert.Equal(OrderStatus.Placed, read.Status);
        Assert.Equal(2 * 899 + 3 * 389, read.GoodsOrderedMinor);
        Assert.Equal(2 * 899 + 3 * 389 + TestShop.Fee, read.TotalMinor);
        Assert.Equal("Kazimierz", read.PickupPointName);
        Assert.False(read.AgeRestricted);
    }

    [Fact]
    public async Task An_order_is_created_with_201_and_its_location()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = shop.Order((await shop.SellsAsync("BREAD"), 1));

        var response = await shop.Admin.PostRawAsync(ApiRoutes.Orders, order);

        Assert.Equal(Created, response.StatusCode);
        Assert.Equal(ApiRoutes.Order.With(order.Id), response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_same_order_again_is_placed_once()
    {
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD");
        var milk = await shop.SellsAsync("MILK");
        var body = shop.Order((bread, 2), (milk, 3));
        var placed = await shop.PlaceAsync(body);

        // The same lines in another order are the same request.
        var again = await shop.PlaceAsync(body with { Lines = [body.Lines[1], body.Lines[0]] });

        Assert.Equal(placed.Code, again.Code);
        Assert.Equal(placed.RowVersion, again.RowVersion);
        Assert.Equal(1, await placed.EventsAsync("order-placed"));
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            body with
            {
                Lines = [body.Lines[0]],
            },
            Conflict,
            "already used by another order"
        );
    }

    [Fact]
    public async Task The_same_order_with_another_tip_is_refused()
    {
        var shop = await TestShop.OpenAsync(api);
        var body = shop.Order((await shop.SellsAsync("BREAD", priceMinor: 1000), 1));
        var placed = await shop.PlaceAsync(body);

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            body with
            {
                TipPercent = 10,
            },
            Conflict,
            "already used by another order"
        );

        Assert.Equal(0, (await placed.ReadAsync()).TipMinor);
    }

    [Fact]
    public async Task An_order_keeps_the_prices_it_was_placed_with()
    {
        var shop = await TestShop.OpenAsync(api);
        var bread = await shop.SellsAsync("BREAD", priceMinor: 899);
        var order = await shop.PlaceAsync((bread, 1));

        await shop.Admin.PutAsync(
            ApiRoutes.Product.With(bread),
            (await shop.ProductAsync(bread)).Edit() with
            {
                PriceMinor = 1999,
            }
        );

        var line = Assert.Single(
            await shop.Admin.ListAsync<OrderLineRow>(ApiRoutes.OrderLines.With(order.Id))
        );
        Assert.Equal(899, line.UnitPriceMinor);
    }

    [Theory]
    [InlineData(905L, 10, 91L)] // 90.5 -> 91
    [InlineData(50L, 5, 3L)] // 2.5 -> 3
    [InlineData(899L, 5, 45L)] // 44.95 -> 45
    public async Task The_tip_is_rounded_half_away_from_zero(long price, int tipPercent, long tip)
    {
        var shop = await TestShop.OpenAsync(api);
        var product = await shop.SellsAsync("THING", price);

        var order = await shop.PlaceAsync(
            shop.Order((product, 1)) with
            {
                TipPercent = tipPercent,
            }
        );

        var read = await order.ReadAsync();
        Assert.Equal(tip, read.TipMinor);
        Assert.Equal(price + TestShop.Fee + tip, read.TotalMinor);
    }

    [Theory]
    [MemberData(nameof(RefusedNames))]
    public async Task An_order_is_refused_with(string mistake)
    {
        var shop = await TestShop.OpenAsync(api);
        var order = shop.Order((await shop.SellsAsync("BREAD"), 1));
        var (change, message) = Refused[mistake];

        await shop.Admin.PostRefusedAsync(ApiRoutes.Orders, change(order), BadRequest, message);
    }

    [Fact]
    public async Task A_quantity_may_be_99()
    {
        var shop = await TestShop.OpenAsync(api);

        var order = await shop.PlaceAsync((await shop.SellsAsync("BREAD"), 99));

        Assert.StartsWith("ORD-", order.Code);
    }

    [Fact]
    public async Task Only_what_the_partner_lists_can_be_ordered()
    {
        var shop = await TestShop.OpenAsync(api);
        var otherShop = await TestShop.OpenAsync(api);
        var hidden = await shop.SellsAsync("SEASONAL");
        await shop.Admin.PutAsync(
            ApiRoutes.Product.With(hidden),
            (await shop.ProductAsync(hidden)).Edit() with
            {
                ListedAvailable = false,
            }
        );

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            shop.Order((hidden, 1)),
            BadRequest,
            "Not available from this partner: SEASONAL."
        );
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            shop.Order((await otherShop.SellsAsync("BREAD"), 1)),
            BadRequest,
            "Not available from this partner"
        );
    }

    [Fact]
    public async Task An_order_needs_an_existing_customer_with_the_address_and_a_pickup_point()
    {
        var shop = await TestShop.OpenAsync(api);
        var stranger = await TestCustomer.CreateAsync(shop.Admin);
        var order = shop.Order((await shop.SellsAsync("BREAD"), 1));

        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            order with
            {
                CustomerId = Guid.CreateVersion7(),
            },
            NotFound,
            "Customer not found"
        );
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            order with
            {
                AddressId = stranger.AddressId,
            },
            NotFound,
            "not one of the customer's"
        );
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            order with
            {
                PickupPointId = Guid.CreateVersion7(),
            },
            NotFound,
            "Pickup point not found"
        );
    }

    [Fact]
    public async Task The_quote_is_the_fee_of_the_distance()
    {
        var shop = await TestShop.OpenAsync(api);

        var quote = await shop.Admin.ReadAsync<QuoteRow>(
            $"{ApiRoutes.Quote}?pickupPointId={shop.PointId}&addressId={shop.Customer.AddressId}"
        );

        Assert.InRange(quote.DistanceM, 2001, 5000);
        Assert.Equal(TestShop.Fee, quote.DeliveryFeeMinor);
        Assert.True(quote.Deliverable);
        Assert.Equal(
            NotFound,
            await shop.Admin.StatusAsync(
                $"{ApiRoutes.Quote}?pickupPointId={Guid.CreateVersion7()}&addressId={shop.Customer.AddressId}"
            )
        );
    }

    [Fact]
    public async Task An_address_beyond_the_last_fee_band_is_too_far()
    {
        var shop = await TestShop.OpenAsync(api);
        var warsaw = await TestCustomer.CreateAsync(
            shop.Admin,
            Valid.Address() with
            {
                City = "Warszawa",
                Latitude = 52.2297m,
                Longitude = 21.0122m,
            }
        );

        var quote = await shop.Admin.ReadAsync<QuoteRow>(
            $"{ApiRoutes.Quote}?pickupPointId={shop.PointId}&addressId={warsaw.AddressId}"
        );
        Assert.False(quote.Deliverable);
        Assert.Null(quote.DeliveryFeeMinor);
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            shop.Order((await shop.SellsAsync("BREAD"), 1)) with
            {
                CustomerId = warsaw.Id,
                AddressId = warsaw.AddressId,
            },
            BadRequest,
            "too far from the pickup point"
        );
    }

    [Fact]
    public async Task A_closed_point_takes_no_orders()
    {
        var shop = await TestShop.OpenAsync(api);
        var route = ApiRoutes.PickupPoint.With(shop.PointId);
        var point = await shop.Admin.ReadAsync<PickupPointRow>(route);

        await shop.Admin.PutAsync(route, point.Edit() with { Status = PickupPointStatus.Closed });

        await TakesNoOrdersAsync(shop);
    }

    [Fact]
    public async Task A_paused_partner_takes_no_orders()
    {
        var shop = await TestShop.OpenAsync(api);
        var route = ApiRoutes.Partner.With(shop.PartnerId);
        var partner = await shop.Admin.ReadAsync<PartnerRow>(route);

        await shop.Admin.PutAsync(route, partner.Edit() with { Status = PartnerStatus.Paused });

        await TakesNoOrdersAsync(shop);
    }

    private static async Task TakesNoOrdersAsync(TestShop shop) =>
        await shop.Admin.PostRefusedAsync(
            ApiRoutes.Orders,
            shop.Order((await shop.SellsAsync("BREAD"), 1)),
            BadRequest,
            "takes no orders now"
        );

    private static PlaceOrder.Command Quantity(PlaceOrder.Command order, int quantity) =>
        order with
        {
            Lines = [order.Lines[0] with { Quantity = quantity }],
        };
}
