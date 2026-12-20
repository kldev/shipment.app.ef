using Microsoft.Playwright;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static Microsoft.Playwright.Assertions;

namespace Shipment.Tests.Browser;

/// <summary>From page to page: back, a page that fails, a page left too early, an unknown address, a list of rows.</summary>
public sealed class NavigationTests(ApiFixture api) : BrowserTest(api)
{
    [Fact]
    public async Task A_page_that_fails_says_so_and_the_rest_keeps_working()
    {
        var page = await OpenLoadedAsync("/customers");
        var failed = page.GetByText("This page could not be loaded");

        await using (await Cleanup.RevokeAsync(Api, "SELECT", "crm.partners"))
        {
            await page.MenuAsync("Partners");
            await Expect(failed).ToBeVisibleAsync();
            await page.MenuAsync("Users");
            await Expect(page.Locator("tbody tr").First).ToBeVisibleAsync();
            await page.MenuAsync("Partners");
            await Expect(failed).ToBeVisibleAsync();
        }

        await page.ButtonAsync("Try again");
        await Expect(page.Locator("tbody a").First).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData("/customers")]
    [InlineData("/partners")]
    public async Task One_step_back_from_a_row_is_the_list_again(string list)
    {
        var page = await OpenAsync(list);
        await page.Locator("tbody a").First.ClickAsync();
        await Expect(page.GetByText("Back to")).ToBeVisibleAsync();

        await page.GoBackAsync();

        await Expect(page.Locator("tbody a").First).ToBeVisibleAsync();
        Assert.Equal(list, new Uri(page.Url).AbsolutePath);
    }

    [Fact]
    public async Task An_unknown_address_is_the_not_found_page()
    {
        var page = await OpenAsync("/dashboard");
        var response = await page.GotoAsync("/nope");
        Assert.Equal(404, response!.Status);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Page not found" }))
            .ToBeVisibleAsync();
    }

    [Fact]
    public async Task Leaving_a_page_before_its_map_has_loaded_breaks_nothing()
    {
        var page = await OpenLoadedAsync("/customers");
        var asked = new TaskCompletionSource<IRoute>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        await page.RouteAsync("**/js/map*.js", asked.SetResult);

        await page.MenuAsync("Couriers");
        var script = await asked.Task.WaitAsync(
            TimeSpan.FromSeconds(10),
            TestContext.Current.CancellationToken
        );
        await page.MenuAsync("Users");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Users" })).ToBeVisibleAsync();
        await script.ContinueAsync();
        // The page has the script too, and then one more round trip: the circuit has seen the late answer.
        await page.EvaluateAsync("url => import(url).then(() => null)", script.Request.Url);
        await page.ButtonAsync("Change theme");
        await page.WaitForFunctionAsync(
            "() => document.documentElement.classList.contains('dark')"
        );
        await page.ButtonAsync("Change theme");

        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Expect(page.Locator("tbody tr").First).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Listing_a_product_does_not_tick_the_next_one()
    {
        var shop = await TestShop.OpenAsync(Api);
        await shop.SellsAsync("FIRST");
        await shop.SellsAsync("SECOND");
        await Api.ExecuteAsync(
            $"UPDATE catalog.products SET listed_available = false WHERE partner_id = '{shop.PartnerId}'"
        );
        var page = await OpenAsync($"/partners/{shop.PartnerId}");
        await page.GetByLabel("Hidden only").CheckAsync();
        var rows = page.Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(2);

        await rows.First.GetByRole(AriaRole.Checkbox).ClickAsync();

        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows.First).ToContainTextAsync("hidden");
        await Expect(rows.First.GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
    }
}
