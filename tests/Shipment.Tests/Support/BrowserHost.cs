using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Playwright;

namespace Shipment.Tests.Support;

/// <summary>
/// The host on a real port (Kestrel) over the fixture's database, and the installed Chrome signed in to it:
/// a Blazor circuit needs a WebSocket, which the in-memory test server does not give a browser.
/// </summary>
internal sealed class BrowserHost : IAsyncDisposable
{
    private readonly Host _host;
    private readonly IPlaywright _playwright;
    private readonly IBrowser _browser;
    private readonly IBrowserContext _context;

    private BrowserHost(
        Host host,
        IPlaywright playwright,
        IBrowser browser,
        IBrowserContext context
    ) => (_host, _playwright, _browser, _context) = (host, playwright, browser, context);

    public static async Task<BrowserHost> StartAsync(ApiFixture api)
    {
        var host = new Host(api.AppConnection);
        host.UseKestrel(0);
        host.StartServer();
        var playwright = await Playwright.CreateAsync();
        var browser = await playwright.Chromium.LaunchAsync(new() { Channel = "chrome" });
        var context = await browser.NewContextAsync(
            new()
            {
                BaseURL = host.ClientOptions.BaseAddress.ToString(),
                ViewportSize = new() { Width = 1440, Height = 900 },
            }
        );
        context.SetDefaultTimeout(10_000);
        var signIn = await context.APIRequest.PostAsync(
            "/auth/login",
            new()
            {
                Form = context
                    .APIRequest.CreateFormData()
                    .Set("username", ApiFixture.Admin)
                    .Set("password", ApiFixture.Password),
            }
        );
        Assert.True(signIn.Ok, $"Sign-in answered {signIn.Status}.");
        return new BrowserHost(host, playwright, browser, context);
    }

    public async Task<IPage> OpenAsync(string path)
    {
        var page = await _context.NewPageAsync();
        await page.GotoAsync(path);
        return page;
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
        await _browser.DisposeAsync();
        _playwright.Dispose();
        await _host.DisposeAsync();
    }

    private sealed class Host(string connection) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:shipment", connection);
            builder.UseSetting("Session:SignInAttemptsPerMinute", "1000");
        }
    }
}
