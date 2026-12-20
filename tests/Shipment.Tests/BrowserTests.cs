using Microsoft.Playwright;
using Shipment.Application.Http;
using static Microsoft.Playwright.Assertions;

namespace Shipment.Tests;

/// <summary>The pages in a real browser: what the HTML of a request does not show.</summary>
[Trait("verify", "browser")]
[Collection(ApiCollection.Name)]
public sealed class BrowserTests(ApiFixture api) : IAsyncLifetime
{
    private BrowserHost _browser = null!;

    public async ValueTask InitializeAsync() => _browser = await BrowserHost.StartAsync(api);

    public ValueTask DisposeAsync() => _browser.DisposeAsync();

    [Fact]
    public async Task Another_customer_in_the_order_wizard_gets_the_fee_of_their_own_address()
    {
        // The shop's own customer lives about 2.3 km from the pickup point, the second one next to it.
        var shop = await GapShop.CreateAsync(api);
        await shop.ProductAsync("WIZARD", 1000);
        await shop.Admin.PostAsync(
            ApiRoutes.CustomerAddresses.With(shop.CustomerId),
            Address(50.0706m, 19.9377m)
        );
        var near = Guid.CreateVersion7();
        await shop.Admin.PostAsync(
            ApiRoutes.Customers,
            new
            {
                id = near,
                displayName = "Next Door",
                email = $"{near:N}@example.com",
            }
        );
        await shop.Admin.PostAsync(
            ApiRoutes.CustomerAddresses.With(near),
            Address(50.0514m, 19.9447m)
        );
        await api.ExecuteAsync(
            $"UPDATE crm.partners SET name = 'Shop {shop.PartnerCode}' WHERE id = '{shop.PartnerId}'"
        );

        var page = await _browser.OpenAsync("/orders");
        await page.ButtonAsync("New order");
        var dialog = page.GetByRole(AriaRole.Dialog);
        var point = dialog.GetByRole(AriaRole.Button, new() { Name = "ul. Miodowa 22" });

        await ChooseCustomerAsync(dialog, $"{shop.CustomerId:N}@example.com");
        await dialog.ButtonAsync($"Shop {shop.PartnerCode}");
        var farFee = await point.InnerTextAsync();

        await dialog.ButtonAsync("1. Customer");
        await ChooseCustomerAsync(dialog, $"{near:N}@example.com");
        await dialog.ButtonAsync($"Shop {shop.PartnerCode}");
        await Expect(point).ToBeVisibleAsync();

        Assert.NotEqual(farFee, await point.InnerTextAsync());
    }

    private static async Task ChooseCustomerAsync(ILocator dialog, string email)
    {
        await dialog.ButtonAsync(email);
        await Expect(dialog.GetByText("Where it goes")).ToBeVisibleAsync();
        await dialog.ButtonAsync("Next");
    }

    private static object Address(decimal latitude, decimal longitude) =>
        new
        {
            id = Guid.CreateVersion7(),
            label = "Door",
            addressLine = "ul. Testowa 1",
            city = "Kraków",
            postcode = "31-055",
            latitude,
            longitude,
            isDefault = true,
        };
}

internal static class BrowserCalls
{
    extension(IPage page)
    {
        public Task ButtonAsync(string name) =>
            page.GetByRole(AriaRole.Button, new() { Name = name }).First.ClickAsync();
    }

    extension(ILocator area)
    {
        public Task ButtonAsync(string name) =>
            area.GetByRole(AriaRole.Button, new() { Name = name }).First.ClickAsync();
    }
}
