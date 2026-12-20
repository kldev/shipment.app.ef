using System.Text.Json.Nodes;
using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Search;

/// <summary>What each context answers to the search of the top bar (spec 009).</summary>
[Trait("verify", "search")]
[Collection(ApiCollection.Name)]
public sealed class SearchTests(ApiFixture api)
{
    [Fact]
    public async Task A_code_finds_its_order_and_the_shipment_of_the_order()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PackedAsync((await shop.SellsAsync("BREAD"), 1));
        var shipment = await order.ShipAsync();

        await FindsAsync(
            shop.Admin,
            ApiRoutes.OrderSearch,
            order.Code.ToLowerInvariant(),
            order.Id
        );
        await FindsAsync(shop.Admin, ApiRoutes.ShipmentSearch, order.Code, shipment.Id);
        await FindsAsync(shop.Admin, ApiRoutes.ShipmentSearch, shipment.Created.Code, shipment.Id);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("name without diacritics")]
    [InlineData("e-mail")]
    [InlineData("phone")]
    public async Task A_customer_is_found_with_their_orders_and_shipments(string by)
    {
        var shop = await TestShop.OpenAsync(api);
        var name = $"Łucja Żółć {Guid.NewGuid():N}"[..20];
        var digits = $"{Random.Shared.Next(100_000_000, 999_999_999)}";
        var route = ApiRoutes.Customer.With(shop.Customer.Id);
        await shop.Admin.PutAsync(
            route,
            (await shop.Admin.ReadAsync<CustomerRow>(route)).Edit() with
            {
                DisplayName = name,
                Phone = $"+48 {digits[..3]}-{digits[3..6]} {digits[6..]}",
            }
        );
        var order = await shop.PackedAsync((await shop.SellsAsync("BREAD"), 1));
        var shipment = await order.ShipAsync();

        var text = by switch
        {
            "name" => name,
            "name without diacritics" => name.ToLowerInvariant()
                .Replace("łucja żółć", "lucja zolc"),
            "e-mail" => $"{shop.Customer.Id:N}@EXAMPLE",
            _ => digits,
        };

        await FindsAsync(shop.Admin, ApiRoutes.CustomerSearch, text, shop.Customer.Id);
        await FindsAsync(shop.Admin, ApiRoutes.OrderSearch, text, order.Id);
        await FindsAsync(shop.Admin, ApiRoutes.ShipmentSearch, text, shipment.Id);
    }

    [Theory]
    [InlineData("swietoslawa")]
    [InlineData("799 123987")]
    [InlineData("ksw 77")]
    public async Task A_courier_is_found_by_name_phone_and_plate(string text)
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var courier = Valid.Courier() with
        {
            DisplayName = "Świętosława Kret",
            Phone = "+48 799 123 987",
            VehicleType = "car",
            VehiclePlate = "KSW 77X",
        };
        await admin.PostAsync(ApiRoutes.Couriers, courier);

        Assert.Contains(courier.Id, await FindAsync(admin, ApiRoutes.CourierSearch, text));
    }

    [Fact]
    public async Task A_partner_is_found_by_name_and_code()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);
        var partner = Valid.Partner();
        partner = partner with { Name = $"Piekarnia {partner.Code} Gżegżółka" };
        await admin.PostAsync(ApiRoutes.Partners, partner);

        await FindsAsync(
            admin,
            ApiRoutes.PartnerSearch,
            partner.Code.ToLowerInvariant(),
            partner.Id
        );
        await FindsAsync(admin, ApiRoutes.PartnerSearch, "gzegzolka", partner.Id);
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
        var admin = await api.AsAsync(ApiFixture.Admin);

        foreach (var text in new[] { "", " a ", "%%", "__", @"\\" })
            Assert.Empty(await FindAsync(admin, route, text));
        Assert.Empty(await admin.ListAsync<JsonObject>(route));
        Assert.InRange((await FindAsync(admin, route, "er")).Count, 0, 5);
        Assert.Equal(Unauthorized, await api.Browser().StatusAsync($"{route}?text=er"));
    }

    /// <summary>The ids found; every context answers with rows of its own.</summary>
    private static async Task<List<Guid>> FindAsync(HttpClient admin, string route, string text) =>
        (await admin.ListAsync<JsonObject>($"{route}?text={Uri.EscapeDataString(text)}"))
            .Select(row => row["id"]!.GetValue<Guid>())
            .ToList();

    private static async Task FindsAsync(HttpClient admin, string route, string text, Guid id) =>
        Assert.Equal([id], await FindAsync(admin, route, text));
}
