using Microsoft.Playwright;
using Shipment.Tests.Support;
using static Microsoft.Playwright.Assertions;

namespace Shipment.Tests.Browser;

/// <summary>What holds on every page: the width, the contrast and the names of the controls, no zeros while loading.</summary>
public sealed class EveryPageTests(ApiFixture api) : BrowserTest(api)
{
    [Theory]
    [InlineData(390)]
    [InlineData(768)]
    [InlineData(1024)]
    public async Task No_page_is_wider_than_a_phone_or_a_tablet(int width)
    {
        var page = await OpenAsync("/dashboard");
        await page.SetViewportSizeAsync(width, 900);

        var wider = new List<string>();
        foreach (var (path, loaded) in await PagesWithDataAsync())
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
        var page = await OpenAsync("/dashboard");
        await page.EvaluateAsync("theme => localStorage.setItem('shipment.theme', theme)", theme);

        var problems = new List<string>();
        foreach (var (path, loaded) in await PagesWithDataAsync())
        {
            await page.GotoAsync(path);
            await Expect(page.Locator(loaded).First).ToBeVisibleAsync();
            problems.AddRange((await AccessibilityProblemsAsync(page)).Select(p => $"{path} {p}"));
        }
        Assert.True(problems.Count == 0, string.Join('\n', problems.Distinct().Take(40)));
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
        await PagesWithDataAsync();
        IPage page;
        await using (await Api.LockAsync(table))
        {
            page = await OpenAsync(path);
            await Expect(page.Locator("main .animate-pulse")).ToBeVisibleAsync();
            Assert.DoesNotMatch(
                @"(^|\s)0(\.00)?(\s|$)",
                await page.Locator("main").InnerTextAsync()
            );
        }
        await Expect(page.Locator(loaded).First).ToBeVisibleAsync();
    }
}
