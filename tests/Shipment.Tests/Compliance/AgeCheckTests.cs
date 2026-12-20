using Shipment.Application.Compliance;
using Shipment.Application.Http;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Compliance;

/// <summary>The age check: which products of a basket need the customer's ID (spec 002).</summary>
[Trait("verify", "compliance")]
[Collection(ApiCollection.Name)]
public sealed class AgeCheckTests(ApiFixture api)
{
    [Fact]
    public async Task The_restricted_products_are_named()
    {
        var shop = await TestShop.OpenAsync(api);
        var juice = await shop.SellsAsync("JUICE");
        var wine = await shop.SellsAsync("WINE", ageRestricted: true);

        var plain = await CheckAsync(shop.Admin, $"productIds={juice}");
        var mixed = await CheckAsync(shop.Admin, $"productIds={juice}&productIds={wine}");

        Assert.False(plain.IdCheckRequired);
        Assert.Empty(plain.RestrictedProducts);
        Assert.True(mixed.IdCheckRequired);
        Assert.Equal(["WINE"], mixed.RestrictedProducts);
    }

    [Fact]
    public async Task An_id_that_is_none_is_a_bad_request()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        Assert.Equal(
            BadRequest,
            await admin.StatusAsync($"{ApiRoutes.AgeCheck}?productIds=not-an-id")
        );
    }

    private static Task<AgeCheckResult> CheckAsync(HttpClient admin, string query) =>
        admin.ReadAsync<AgeCheckResult>($"{ApiRoutes.AgeCheck}?{query}");
}
