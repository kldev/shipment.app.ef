using System.Net;
using System.Text.Json.Nodes;
using Shipment.Application.Http;

namespace Shipment.Tests;

/// <summary>What each context answers to the search of the top bar (spec 009).</summary>
[Trait("verify", "search")]
[Collection(ApiCollection.Name)]
public sealed class SearchTests(ApiFixture api)
{
    private static Task<JsonArray> FindAsync(HttpClient admin, string route, string text) =>
        admin.ListAsync($"{route}?text={Uri.EscapeDataString(text)}");

    private static async Task FindsAsync(HttpClient admin, string route, string text, Guid id) =>
        Assert.Equal(
            id,
            Assert.Single(await FindAsync(admin, route, text))!["id"]!.GetValue<Guid>()
        );

    /// <summary>A customer with a name and a phone of their own, and one order with its shipment.</summary>
    private async Task<(
        DispatchTests.Shop Shop,
        string Name,
        Guid OrderId,
        JsonObject Shipment
    )> NamedAsync(string phone)
    {
        var shop = await DispatchTests.ShopAsync(api);
        var name = $"Łucja Żółć {Guid.NewGuid():N}"[..20];
        await api.ExecuteAsync(
            $"UPDATE crm.customers SET display_name = '{name}', phone = '{phone}' WHERE id = '{shop.CustomerId}'"
        );
        var order = await DispatchTests.PackedOrderAsync(shop, (shop.Bread, 1));
        return (shop, name, order, await DispatchTests.ShipmentAsync(api, shop.Admin, order));
    }

    [Fact]
    public async Task A_code_finds_its_order_and_the_shipment_of_the_order()
    {
        var (shop, _, order, shipment) = await NamedAsync("+48 511 000 001");
        var shipmentId = shipment["id"]!.GetValue<Guid>();
        var orderCode = shipment["orderCode"]!.GetValue<string>();

        await FindsAsync(shop.Admin, ApiRoutes.OrderSearch, orderCode.ToLowerInvariant(), order);
        await FindsAsync(shop.Admin, ApiRoutes.ShipmentSearch, orderCode, shipmentId);
        await FindsAsync(
            shop.Admin,
            ApiRoutes.ShipmentSearch,
            shipment["code"]!.GetValue<string>(),
            shipmentId
        );
    }

    [Theory]
    [InlineData("name")]
    [InlineData("name without diacritics")]
    [InlineData("e-mail")]
    [InlineData("phone")]
    public async Task A_customer_is_found_with_their_orders_and_shipments(string by)
    {
        var digits = $"{Random.Shared.Next(100_000_000, 999_999_999)}";
        var (shop, name, order, shipment) = await NamedAsync(
            $"+48 {digits[..3]}-{digits[3..6]} {digits[6..]}"
        );
        var text = by switch
        {
            "name" => name,
            "name without diacritics" => name.ToLowerInvariant()
                .Replace("łucja żółć", "lucja zolc"),
            "e-mail" => $"{shop.CustomerId:N}@EXAMPLE",
            _ => digits,
        };

        await FindsAsync(shop.Admin, ApiRoutes.CustomerSearch, text, shop.CustomerId);
        await FindsAsync(shop.Admin, ApiRoutes.OrderSearch, text, order);
        await FindsAsync(
            shop.Admin,
            ApiRoutes.ShipmentSearch,
            text,
            shipment["id"]!.GetValue<Guid>()
        );
    }

    [Fact]
    public async Task A_courier_is_found_by_name_phone_and_plate()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var id = Guid.CreateVersion7();
        await admin.PostAsync(ApiRoutes.Couriers, CarriersTests.Courier(id, "car", "KR 1234"));
        await api.ExecuteAsync(
            $"UPDATE carriers.couriers SET display_name = 'Świętosława Kret', phone = '+48 799 123 987', vehicle_plate = 'KSW 77X' WHERE id = '{id}'"
        );

        foreach (var text in new[] { "swietoslawa", "799 123987", "ksw 77" })
            await FindsAsync(admin, ApiRoutes.CourierSearch, text, id);
    }

    [Fact]
    public async Task A_partner_is_found_by_name_and_code()
    {
        var shop = await GapShop.CreateAsync(api);
        await api.ExecuteAsync(
            $"UPDATE crm.partners SET name = 'Piekarnia {shop.PartnerCode} Gżegżółka' WHERE id = '{shop.PartnerId}'"
        );

        await FindsAsync(
            shop.Admin,
            ApiRoutes.PartnerSearch,
            shop.PartnerCode.ToLowerInvariant(),
            shop.PartnerId
        );
        await FindsAsync(shop.Admin, ApiRoutes.PartnerSearch, "gzegzolka", shop.PartnerId);
    }

    [Theory]
    [InlineData(ApiRoutes.OrderSearch)]
    [InlineData(ApiRoutes.ShipmentSearch)]
    [InlineData(ApiRoutes.CustomerSearch)]
    [InlineData(ApiRoutes.CourierSearch)]
    [InlineData(ApiRoutes.PartnerSearch)]
    public async Task Too_little_text_and_wildcards_find_nothing_and_a_list_has_five_at_most(
        string route
    )
    {
        var (shop, _, _, _) = await NamedAsync("+48 511 000 002");
        foreach (var text in new[] { "", " a ", "%%", "__", @"\\" })
            Assert.Empty(await FindAsync(shop.Admin, route, text));
        Assert.Empty(await shop.Admin.ListAsync(route));
        Assert.InRange((await FindAsync(shop.Admin, route, "er")).Count, 0, 5);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            await api.Browser().GetStatusAsync($"{route}?text=er")
        );
    }
}
