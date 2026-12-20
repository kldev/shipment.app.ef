using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Shipment.Application.Http;
using Shipment.Tests.Scenarios;
using Shipment.Tests.Support;
using static Microsoft.Playwright.Assertions;

namespace Shipment.Tests.Browser;

/// <summary>A test in the installed Chrome, signed in to a host of its own over the shared database.</summary>
[Trait("verify", "browser")]
[Collection(ApiCollection.Name)]
public abstract class BrowserTest(ApiFixture api) : IAsyncLifetime
{
    private BrowserHost _browser = null!;

    protected ApiFixture Api => api;

    public async ValueTask InitializeAsync() => _browser = await BrowserHost.StartAsync(api);

    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    protected Task<IPage> OpenAsync(string path) => _browser.OpenAsync(path);

    /// <summary>A page whose circuit works already: its rows come from the server after the first render.</summary>
    protected async Task<IPage> OpenLoadedAsync(string path, string loaded = "tbody a")
    {
        var page = await OpenAsync(path);
        await Expect(page.Locator(loaded).First).ToBeVisibleAsync();
        return page;
    }

    /// <summary>Every page with something on it, and what shows that it has loaded.</summary>
    protected async Task<(string Path, string Loaded)[]> PagesWithDataAsync()
    {
        var shop = await TestShop.OpenAsync(api);
        var order = await shop.PlaceAsync((await shop.SellsAsync("NARROW"), 2));
        await order.StartPickingAsync();
        var courier = await TestCourier.AddAsync(shop.Admin);
        await shop.Admin.PostAsync(ApiRoutes.CourierDocuments, Valid.Document(courier.Id));
        return
        [
            ("/dashboard", "main section li a"),
            ("/orders", "tbody a"),
            ($"/orders/{order.Id}", "tfoot"),
            ("/picking", "main li a"),
            ($"/picking/{order.Id}", "main li button"),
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

    /// <summary>What axe finds on the page, without the map: Leaflet's own markup over OpenStreetMap's pictures.</summary>
    protected static async Task<List<string>> AccessibilityProblemsAsync(IPage page)
    {
        var result = await page.RunAxe(
            new AxeRunContext { Exclude = [new AxeSelector(".leaflet-container")] }
        );
        return result
            .Violations.SelectMany(v =>
                v.Nodes.Select(n => $"{v.Id}: {n.Html[..Math.Min(n.Html.Length, 120)]}")
            )
            .ToList();
    }
}

internal static class PageCalls
{
    extension(IPage page)
    {
        /// <summary>The search field of the top bar.</summary>
        public ILocator SearchField() =>
            page.GetByRole(AriaRole.Combobox, new() { Name = "Search", Exact = true });

        public ILocator SearchResults() => page.GetByRole(AriaRole.Option);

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
