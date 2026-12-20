using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static Microsoft.Playwright.Assertions;

namespace Shipment.Tests.Browser;

/// <summary>The dashboard: what waits for a person (spec 008).</summary>
public sealed class DashboardTests(ApiFixture api) : BrowserTest(api)
{
    [Fact]
    public async Task It_counts_what_waits_and_leads_to_it()
    {
        var shop = await TestShop.OpenAsync(Api);
        var bread = await shop.SellsAsync("BREAD");
        await shop.PlaceAsync((bread, 1));
        var page = await OpenAsync("/dashboard");
        var toPack = Number(page, "Orders to pack");
        var before = int.Parse(await toPack.InnerTextAsync());

        // Without a reload: the page refreshes itself.
        await shop.PlaceAsync((bread, 1));
        await Expect(toPack).ToHaveTextAsync($"{before + 1}", new() { Timeout = 15_000 });

        await page.GetByRole(AriaRole.Link, new() { Name = "Open picking" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/picking$"));
    }

    [Fact]
    public async Task It_counts_a_shipment_until_it_has_a_courier()
    {
        var shop = await TestShop.OpenAsync(Api);
        var shipment = await shop.ShipmentAsync();
        await shop.ShipmentAsync();
        var page = await OpenAsync("/dashboard");
        var waiting = Number(page, "Shipments without a courier");
        var before = int.Parse(await waiting.InnerTextAsync());

        await shipment.AssignAsync(await TestCourier.ReadyAsync(shop.Admin));

        await page.ReloadAsync();
        await Expect(waiting).ToHaveTextAsync($"{before - 1}");
    }

    [Fact]
    public async Task It_shows_a_late_shipment_until_it_is_on_time()
    {
        var shop = await TestShop.OpenAsync(Api);
        var shipment = await shop.ShipmentAsync();
        var courier = await TestCourier.ReadyAsync(shop.Admin);
        await shipment.AssignAsync(courier);
        await shipment.RouteAsync(courier);
        // Promised before anything else in the database, so it is the first of the late ones.
        await PromiseAsync("now() - interval '2 years'");
        var page = await OpenAsync("/dashboard");
        var late = page.GetByRole(AriaRole.Region, new() { Name = "Running late" })
            .GetByRole(AriaRole.Link, new() { Name = shipment.Created.Code });
        await Expect(late).ToBeVisibleAsync();

        await PromiseAsync("now() + interval '1 day'");
        await page.ReloadAsync();
        await Expect(page.Locator("main .animate-pulse")).ToHaveCountAsync(0);
        await Expect(late).ToHaveCountAsync(0);

        Task PromiseAsync(string time) =>
            Api.ExecuteAsync(
                $"UPDATE tracking.routes SET promised_at = {time} WHERE shipment_id = '{shipment.Id}'"
            );
    }

    [Fact]
    public async Task It_says_that_nothing_waits()
    {
        await Api.ExecuteAsync(
            """
            CREATE TABLE public.waiting AS
                SELECT id, status FROM ordering.orders WHERE status IN ('placed', 'picking');
            UPDATE ordering.orders SET status = 'cancelled' WHERE id IN (SELECT id FROM public.waiting);
            """
        );
        await using var restored = new Cleanup(
            Api,
            """
            UPDATE ordering.orders AS o SET status = w.status FROM public.waiting AS w WHERE w.id = o.id;
            DROP TABLE public.waiting;
            """
        );
        var page = await OpenAsync("/dashboard");
        var card = page.GetByRole(AriaRole.Region, new() { Name = "Orders to pack" });

        await Expect(card.GetByText("Nothing to pack.")).ToBeVisibleAsync();
        Assert.DoesNotContain("0", await card.InnerTextAsync());
    }

    [Fact]
    public async Task A_card_fails_alone()
    {
        await PagesWithDataAsync();
        await using var revoked = await Cleanup.RevokeAsync(
            Api,
            "SELECT",
            "compliance.courier_documents"
        );
        var page = await OpenAsync("/dashboard");

        await Expect(Number(page, "Orders to pack")).ToBeVisibleAsync();
        var failed = page.GetByRole(AriaRole.Region)
            .Filter(new() { HasText = "This could not be read." });
        await Expect(failed).ToHaveCountAsync(1);
        await Expect(failed).ToContainTextAsync("Courier documents");
    }

    private static ILocator Number(IPage page, string card) =>
        page.GetByRole(AriaRole.Region, new() { Name = card }).Locator("span.text-3xl");
}
