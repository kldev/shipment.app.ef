using Microsoft.Playwright;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static Microsoft.Playwright.Assertions;

namespace Shipment.Tests.Browser;

/// <summary>Dialogs with a form: the focus, the typed text, a save that fails, the map.</summary>
public sealed class DialogTests(ApiFixture api) : BrowserTest(api)
{
    [Fact]
    public async Task A_save_that_fails_keeps_the_dialog_and_works_the_second_time()
    {
        var name = $"Retry {Guid.NewGuid():N}";
        var page = await OpenAsync("/customers");
        await page.ButtonAsync("New customer");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Name").FillAsync(name);
        await dialog.GetByLabel("E-mail").FillAsync($"{Guid.NewGuid():N}@example.com");

        await using (await Cleanup.RevokeAsync(Api, "INSERT", "crm.customers"))
        {
            await dialog.ButtonAsync("Save");
            await Expect(dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("Try again");
        }

        await Expect(dialog.GetByLabel("Name")).ToHaveValueAsync(name);
        await dialog.ButtonAsync("Save");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = name })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_dialog_keeps_the_focus_and_the_typed_text_until_it_is_closed()
    {
        var page = await OpenAsync("/customers");
        await page.ButtonAsync("New customer");
        var dialog = page.GetByRole(AriaRole.Dialog);
        var name = dialog.GetByLabel("Name");
        await Expect(name).ToBeFocusedAsync();
        await name.FillAsync("Draft");

        for (var i = 0; i < 8; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            // The browser's own controls may take a turn (then it is the body), the page behind never.
            Assert.True(
                await page.EvaluateAsync<bool>(
                    "() => document.activeElement === document.body || !!document.activeElement.closest('dialog')"
                )
            );
        }

        await page.Mouse.ClickAsync(20, 700);
        await Expect(name).ToHaveValueAsync("Draft");
        await page.Keyboard.PressAsync("Escape");
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "New customer" }))
            .ToBeFocusedAsync();
    }

    [Theory]
    [InlineData("customers")]
    [InlineData("partners")]
    public async Task The_map_of_a_form_leaves_its_buttons_alone(string list)
    {
        var shop = await TestShop.OpenAsync(Api);
        var id = list == "customers" ? shop.Customer.Id : shop.PartnerId;
        var page = await OpenAsync($"/{list}/{id}");
        await page.ButtonAsync("Add");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Expect(dialog.Locator(".leaflet-container")).ToBeVisibleAsync();

        var map = (await dialog.Locator(".leaflet-container").BoundingBoxAsync())!;
        var save = (
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Save" }).BoundingBoxAsync()
        )!;
        Assert.True(
            map.Y + map.Height <= save.Y,
            $"The map ends {map.Y + map.Height - save.Y} px too low."
        );
    }
}
