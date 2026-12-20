using Microsoft.Playwright;
using Shipment.Application.Crm;
using Shipment.Application.Http;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static Microsoft.Playwright.Assertions;

namespace Shipment.Tests.Browser;

/// <summary>The wizard of a new order.</summary>
public sealed class OrderWizardTests(ApiFixture api) : BrowserTest(api)
{
    [Fact]
    public async Task Another_customer_gets_the_fee_of_their_own_address()
    {
        // The shop's own customer lives about 2.3 km from the pickup point, the second one next to it.
        var shop = await TestShop.OpenAsync(Api);
        await shop.SellsAsync("WIZARD");
        var route = ApiRoutes.Partner.With(shop.PartnerId);
        await shop.Admin.PutAsync(
            route,
            (await shop.Admin.ReadAsync<PartnerRow>(route)).Edit() with
            {
                Name = $"Shop {shop.PartnerCode}",
            }
        );
        var neighbour = await TestCustomer.CreateAsync(
            shop.Admin,
            Valid.Address() with
            {
                Latitude = Valid.PointLatitude,
                Longitude = Valid.PointLongitude,
            }
        );
        var page = await OpenAsync("/orders");
        await page.ButtonAsync("New order");
        var dialog = page.GetByRole(AriaRole.Dialog);
        var point = dialog.GetByRole(AriaRole.Button, new() { Name = "ul. Miodowa 22" });

        await ChooseAsync(shop.Customer);
        var farFee = await point.InnerTextAsync();
        await dialog.ButtonAsync("1. Customer");
        await ChooseAsync(neighbour);
        await Expect(point).ToBeVisibleAsync();

        Assert.NotEqual(farFee, await point.InnerTextAsync());

        async Task ChooseAsync(TestCustomer customer)
        {
            await dialog.ButtonAsync(customer.Email);
            await Expect(dialog.GetByText("Where it goes")).ToBeVisibleAsync();
            await dialog.ButtonAsync("Next");
            await dialog.ButtonAsync($"Shop {shop.PartnerCode}");
        }
    }
}
