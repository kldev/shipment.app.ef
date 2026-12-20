using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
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

    [Fact]
    public async Task A_save_that_fails_keeps_the_dialog_and_works_the_second_time()
    {
        var name = $"Retry {Guid.NewGuid():N}";
        var page = await _browser.OpenAsync("/customers");
        await page.ButtonAsync("New customer");
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByLabel("Name").FillAsync(name);
        await dialog.GetByLabel("E-mail").FillAsync($"{Guid.NewGuid():N}@example.com");

        await api.ExecuteAsync("REVOKE INSERT ON crm.customers FROM shipment_api");
        try
        {
            await dialog.ButtonAsync("Save");
            await Expect(dialog.GetByRole(AriaRole.Alert)).ToContainTextAsync("Try again");
        }
        finally
        {
            await api.ExecuteAsync("GRANT INSERT ON crm.customers TO shipment_api");
        }

        await Expect(dialog.GetByLabel("Name")).ToHaveValueAsync(name);
        await dialog.ButtonAsync("Save");
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = name })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_page_that_fails_says_so_and_the_rest_keeps_working()
    {
        var page = await _browser.OpenAsync("/customers");
        await Expect(page.Locator("tbody a").First).ToBeVisibleAsync();
        var failed = page.GetByText("This page could not be loaded");

        await api.ExecuteAsync("REVOKE SELECT ON crm.partners FROM shipment_api");
        try
        {
            await page.MenuAsync("Partners");
            await Expect(failed).ToBeVisibleAsync();
            await page.MenuAsync("Users");
            await Expect(page.Locator("tbody tr").First).ToBeVisibleAsync();
            await page.MenuAsync("Partners");
            await Expect(failed).ToBeVisibleAsync();
        }
        finally
        {
            await api.ExecuteAsync("GRANT SELECT ON crm.partners TO shipment_api");
        }

        await page.ButtonAsync("Try again");
        await Expect(page.Locator("tbody a").First).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Listing_a_product_does_not_tick_the_next_one()
    {
        var shop = await GapShop.CreateAsync(api);
        await shop.ProductAsync("FIRST", 1000);
        await shop.ProductAsync("SECOND", 1000);
        await api.ExecuteAsync(
            $"UPDATE catalog.products SET listed_available = false WHERE partner_id = '{shop.PartnerId}'"
        );
        var page = await _browser.OpenAsync($"/partners/{shop.PartnerId}");
        await page.GetByLabel("Hidden only").CheckAsync();
        var rows = page.Locator("tbody tr");
        await Expect(rows).ToHaveCountAsync(2);

        await rows.First.GetByRole(AriaRole.Checkbox).ClickAsync();

        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows.First).ToContainTextAsync("hidden");
        await Expect(rows.First.GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
    }

    [Theory]
    [InlineData("/customers")]
    [InlineData("/partners")]
    public async Task One_step_back_from_a_row_is_the_list_again(string list)
    {
        var page = await _browser.OpenAsync(list);
        await page.Locator("tbody a").First.ClickAsync();
        await Expect(page.GetByText("Back to")).ToBeVisibleAsync();

        await page.GoBackAsync();

        await Expect(page.Locator("tbody a").First).ToBeVisibleAsync();
        Assert.Equal(list, new Uri(page.Url).AbsolutePath);
    }

    [Fact]
    public async Task An_unknown_address_is_the_not_found_page()
    {
        var page = await _browser.OpenAsync("/dashboard");
        var response = await page.GotoAsync("/nope");
        Assert.Equal(404, response!.Status);
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Page not found" }))
            .ToBeVisibleAsync();
    }

    [Fact]
    public async Task Leaving_a_page_before_its_map_has_loaded_breaks_nothing()
    {
        var page = await _browser.OpenAsync("/customers");
        await Expect(page.Locator("tbody a").First).ToBeVisibleAsync();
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
    public async Task A_dialog_keeps_the_focus_and_the_typed_text_until_it_is_closed()
    {
        var page = await _browser.OpenAsync("/customers");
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
    [InlineData(390)]
    [InlineData(768)]
    [InlineData(1024)]
    public async Task No_page_is_wider_than_a_phone_or_a_tablet(int width)
    {
        var page = await _browser.OpenAsync("/dashboard");
        await page.SetViewportSizeAsync(width, 900);

        var wider = new List<string>();
        foreach (var (path, loaded) in await PagesAsync())
        {
            await page.GotoAsync(path);
            await Expect(page.Locator(loaded).First).ToBeVisibleAsync();
            var extra = await page.EvaluateAsync<int>(
                "() => document.documentElement.scrollWidth - window.innerWidth"
            );
            if (extra > 0)
                wider.Add($"{path} by {extra} px");
        }
        Assert.Empty(wider);
    }

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task Every_page_can_be_read_and_every_control_has_a_name(string theme)
    {
        var page = await _browser.OpenAsync("/dashboard");
        await page.EvaluateAsync("theme => localStorage.setItem('shipment.theme', theme)", theme);

        var problems = new List<string>();
        foreach (var (path, loaded) in await PagesAsync())
        {
            await page.GotoAsync(path);
            await Expect(page.Locator(loaded).First).ToBeVisibleAsync();
            // The map is Leaflet's own markup over OpenStreetMap's pictures.
            var result = await page.RunAxe(
                new AxeRunContext { Exclude = [new AxeSelector(".leaflet-container")] }
            );
            problems.AddRange(
                result.Violations.SelectMany(v =>
                    v.Nodes.Select(n => $"{path} {v.Id}: {n.Html[..Math.Min(n.Html.Length, 120)]}")
                )
            );
        }
        Assert.True(problems.Count == 0, string.Join('\n', problems.Distinct().Take(40)));
    }

    /// <summary>Every page with something on it, and what shows that it has loaded.</summary>
    private async Task<(string Path, string Loaded)[]> PagesAsync()
    {
        var shop = await GapShop.CreateAsync(api);
        var product = await shop.ProductAsync("NARROW", 1000);
        var order = Guid.CreateVersion7();
        await shop.Admin.PostAsync(ApiRoutes.Orders, shop.OrderBody(order, 5, (product, 2)));
        var placed = await shop.Admin.GetObjectAsync(ApiRoutes.Order.With(order));
        await shop.Admin.PostAsync(
            ApiRoutes.OrderPickingStart.With(order),
            new { rowVersion = placed.RowVersion() }
        );
        return
        [
            ("/dashboard", "main .leaflet-container"),
            ("/orders", "tbody a"),
            ($"/orders/{order}", "tfoot"),
            ("/picking", "main li a"),
            ($"/picking/{order}", "main li button"),
            ("/shipments", "main table, main .border-dashed"),
            ("/couriers", "tbody button"),
            ("/compliance", "tbody button"),
            ("/partners", "tbody a"),
            ($"/partners/{shop.PartnerId}", "tbody button"),
            ("/customers", "tbody a"),
            ("/billing", "tbody td"),
            ("/users", "tbody td"),
        ];
    }

    [Theory]
    [InlineData("/orders", "ordering.orders", "tbody a")]
    [InlineData("/billing", "billing.entries", "tbody td")]
    [InlineData("/compliance", "compliance.courier_documents", "tbody button")]
    [InlineData("/couriers", "carriers.couriers", "tbody button")]
    public async Task A_page_that_waits_for_its_data_shows_no_zeros(
        string path,
        string table,
        string loaded
    )
    {
        await PagesAsync();
        IPage page;
        await using (await api.LockAsync(table))
        {
            page = await _browser.OpenAsync(path);
            await Expect(page.Locator("main .animate-pulse")).ToBeVisibleAsync();
            Assert.DoesNotMatch(
                @"(^|\s)0(\.00)?(\s|$)",
                await page.Locator("main").InnerTextAsync()
            );
        }
        await Expect(page.Locator(loaded).First).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData("customers")]
    [InlineData("partners")]
    public async Task The_map_of_a_form_leaves_its_buttons_alone(string list)
    {
        var shop = await GapShop.CreateAsync(api);
        var id = list == "customers" ? shop.CustomerId : shop.PartnerId;
        var page = await _browser.OpenAsync($"/{list}/{id}");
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
        public Task MenuAsync(string name) =>
            page.GetByRole(AriaRole.Navigation)
                .GetByRole(AriaRole.Link, new() { Name = name, Exact = true })
                .ClickAsync();

        public Task ButtonAsync(string name) =>
            page.GetByRole(AriaRole.Button, new() { Name = name }).First.ClickAsync();
    }

    extension(ILocator area)
    {
        public Task ButtonAsync(string name) =>
            area.GetByRole(AriaRole.Button, new() { Name = name }).First.ClickAsync();
    }
}
