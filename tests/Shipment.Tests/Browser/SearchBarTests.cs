using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Shipment.Application.Http;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static Microsoft.Playwright.Assertions;

namespace Shipment.Tests.Browser;

/// <summary>The search of the top bar: the keyboard, the mouse, late answers and a context that fails (spec 009).</summary>
public sealed class SearchBarTests(ApiFixture api) : BrowserTest(api)
{
    [Fact]
    public async Task An_order_is_opened_with_the_keyboard_alone_and_then_another_one()
    {
        var shop = await TestShop.OpenAsync(Api);
        var bread = await shop.SellsAsync("BREAD");
        var first = await shop.PlaceAsync((bread, 1));
        var second = await shop.PlaceAsync((bread, 1));
        var page = await OpenLoadedAsync("/customers");

        foreach (var order in new[] { first, second })
        {
            await page.Keyboard.PressAsync("Control+K");
            await Expect(page.SearchField()).ToBeFocusedAsync();
            await page.Keyboard.TypeAsync(order.Code);
            await Expect(page.SearchResults().First).ToContainTextAsync(order.Code);
            await Expect(page.SearchResults().First).ToHaveAttributeAsync("aria-selected", "true");
            await page.Keyboard.PressAsync("Enter");
            await Expect(page).ToHaveURLAsync(new Regex($"/orders/{order.Id}$"));
            await Expect(page.GetByRole(AriaRole.Heading, new() { Name = order.Code }))
                .ToBeVisibleAsync();
            await Expect(page.SearchField()).ToHaveValueAsync("");
        }
    }

    [Fact]
    public async Task Enter_before_the_results_opens_the_first_one()
    {
        var shop = await TestShop.OpenAsync(Api);
        var page = await OpenLoadedAsync("/customers");

        await page.SearchField().FillAsync(shop.Customer.Email);
        await page.SearchField().PressAsync("Enter");

        await Expect(page).ToHaveURLAsync(new Regex($"/customers/{shop.Customer.Id}$"));
    }

    [Fact]
    public async Task What_is_typed_the_moment_the_page_appears_is_searched()
    {
        var shop = await TestShop.OpenAsync(Api);
        // A tab whose first page with a search is the one below: there the heading takes the focus last.
        var page = await OpenAsync("/nope");
        // Faster than any person: in the same moment in which the field is drawn.
        await page.AddInitScriptAsync(
            $$"""
            new MutationObserver((_, observer) => {
                const field = document.querySelector("input[role=combobox]");
                if (!field) return;
                observer.disconnect();
                field.focus();
                field.value = "{{shop.Customer.Email}}";
                field.dispatchEvent(new Event("input", { bubbles: true }));
            }).observe(document, { childList: true, subtree: true });
            """
        );

        await page.GotoAsync("/customers");

        await Expect(page.SearchResults()).ToHaveCountAsync(1);
        await Expect(page.SearchField()).ToBeFocusedAsync();
    }

    [Fact]
    public async Task An_opened_result_has_the_focus_on_its_heading()
    {
        var admin = await Api.AsAsync(ApiFixture.Admin);
        var courier = Valid.Courier() with { DisplayName = $"Heading {Guid.NewGuid():N}" };
        await admin.PostAsync(ApiRoutes.Couriers, courier);
        var page = await OpenLoadedAsync("/billing", "tbody td");

        await page.SearchField().FillAsync(courier.DisplayName);
        await Expect(page.SearchResults()).ToHaveCountAsync(1);
        await page.SearchField().PressAsync("Enter");

        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Couriers", Exact = true }))
            .ToBeFocusedAsync();
    }

    [Fact]
    public async Task The_results_are_moved_through_with_the_arrows_clicked_and_closed()
    {
        var shop = await TestShop.OpenAsync(Api);
        var shipment = await shop.ShipmentAsync();
        var page = await OpenLoadedAsync("/customers");

        // The order, its shipment and the customer.
        await page.SearchField().FillAsync(shop.Customer.Email);
        await Expect(page.SearchResults()).ToHaveCountAsync(3);
        Assert.Empty(await AccessibilityProblemsAsync(page));
        await page.SearchField().PressAsync("ArrowDown");
        await Expect(page.SearchResults().Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        await page.SearchField().PressAsync("Escape");
        await Expect(page.SearchResults()).ToHaveCountAsync(0);

        await page.SearchField().PressAsync("ArrowDown");
        await page.SearchResults().Nth(1).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"/shipments/{shipment.Id}$"));
        await Expect(page.SearchResults()).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Results_of_an_older_text_are_never_shown()
    {
        var shop = await TestShop.OpenAsync(Api);
        var page = await OpenLoadedAsync("/billing", "tbody td");

        await using (await Api.LockAsync("crm.customers"))
        {
            await page.SearchField().FillAsync(shop.Customer.Email);
            await Api.WaitForBlockedReadAsync("crm.customers");
            await page.SearchField().FillAsync("nobody has this name");
        }

        await Expect(page.GetByText("Nothing found for"))
            .ToContainTextAsync("nobody has this name");
        await Expect(page.SearchResults()).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task The_rest_is_found_when_one_context_cannot_be_read()
    {
        var shop = await TestShop.OpenAsync(Api);
        await using var revoked = await Cleanup.RevokeAsync(Api, "SELECT", "dispatch.shipments");
        var page = await OpenAsync("/customers");

        await page.SearchField().FillAsync(shop.Customer.Email);

        await Expect(page.GetByText("Shipments could not be searched.")).ToBeVisibleAsync();
        await Expect(page.SearchResults()).ToHaveCountAsync(1);
    }

    [Fact]
    public async Task A_found_courier_is_shown_alone()
    {
        var admin = await Api.AsAsync(ApiFixture.Admin);
        var courier = Valid.Courier() with { DisplayName = $"Solo {Guid.NewGuid():N}" };
        await admin.PostAsync(ApiRoutes.Couriers, courier);
        await TestCourier.AddAsync(admin);
        var page = await OpenAsync("/couriers");
        await page.ButtonAsync("Busy");

        await page.SearchField().FillAsync(courier.DisplayName.ToLowerInvariant());
        await page.SearchResults().First.ClickAsync();

        await Expect(page.Locator("tbody tr")).ToHaveCountAsync(1);
        await Expect(page.Locator("tbody tr")).ToContainTextAsync(courier.DisplayName);
        await page.GetByRole(AriaRole.Link, new() { Name = "show all" }).ClickAsync();
        await Expect(page.Locator("tbody tr").Nth(1)).ToBeVisibleAsync();
    }
}
