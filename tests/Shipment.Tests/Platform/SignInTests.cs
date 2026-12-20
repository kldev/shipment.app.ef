using Shipment.Application.Http;
using Shipment.Application.Platform;
using Shipment.Domain.Platform;
using Shipment.Tests.Support;
using static System.Net.HttpStatusCode;

namespace Shipment.Tests.Platform;

/// <summary>The sign-in, the session the API needs, and who is signed in (ADR 0006).</summary>
[Trait("verify", "platform")]
[Collection(ApiCollection.Name)]
public sealed class SignInTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_wrong_password_an_unknown_user_and_an_email_are_no_way_in()
    {
        var browser = api.Browser();
        foreach (
            var (username, password) in new[]
            {
                (ApiFixture.Admin, "nope"),
                ("nobody", ApiFixture.Password),
                // The e-mail is for notifications only, never a way in.
                ("admin@shipment.local", ApiFixture.Password),
            }
        )
        {
            var response = await SignInAsync(browser, username, password);
            Assert.Equal(Redirect, response.StatusCode);
            Assert.StartsWith("/sign-in?error=invalid", response.Headers.Location!.OriginalString);
            Assert.False(response.Headers.Contains("Set-Cookie"));
        }
    }

    [Theory]
    [InlineData(ApiRoutes.Me)]
    [InlineData(ApiRoutes.Partners)]
    public async Task The_api_needs_a_session(string route) =>
        Assert.Equal(Unauthorized, await api.Browser().StatusAsync(route));

    [Fact]
    public async Task An_inactive_account_cannot_sign_in()
    {
        var username = await api.AddAdminAsync($"left.{Guid.NewGuid():N}"[..20], "Left Already");
        await api.ExecuteAsync(
            $"UPDATE identity.users SET status = 'inactive' WHERE username = '{username}'"
        );

        var response = await SignInAsync(api.Browser(), username, ApiFixture.Password);

        Assert.StartsWith("/sign-in?error=inactive", response.Headers.Location!.OriginalString);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task An_open_session_ends_when_its_account_is_made_inactive()
    {
        var username = await api.AddAdminAsync($"leaving.{Guid.NewGuid():N}"[..20], "Leaving Now");
        var session = await api.AsAsync(username);
        Assert.Equal(OK, await session.StatusAsync(ApiRoutes.Me));

        await api.ExecuteAsync(
            $"UPDATE identity.users SET status = 'inactive' WHERE username = '{username}'"
        );

        Assert.Equal(Unauthorized, await session.StatusAsync(ApiRoutes.Me));
    }

    [Fact]
    public async Task The_pages_are_closed_to_an_account_made_inactive()
    {
        var username = await api.AddAdminAsync($"leaving.{Guid.NewGuid():N}"[..20], "Leaving Now");
        var session = await api.AsAsync(username);
        await api.ExecuteAsync(
            $"UPDATE identity.users SET status = 'inactive' WHERE username = '{username}'"
        );

        var page = await session.GetAsync("/dashboard", Ct);

        Assert.Equal(Redirect, page.StatusCode);
        Assert.Contains("/sign-in", page.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_demo_sign_in_opens_a_session_for_the_api()
    {
        // DemoSignIn is on in appsettings.Development (the tests' environment): no password, the default admin.
        var browser = api.Browser();
        var login = await browser.PostAsync(
            "/auth/demo-login",
            new FormUrlEncodedContent(new Dictionary<string, string>()),
            Ct
        );
        Assert.Equal(Redirect, login.StatusCode);
        Assert.Equal("/dashboard", login.Headers.Location!.OriginalString);

        var me = await browser.ReadAsync<UserRow>(ApiRoutes.Me);
        Assert.Equal(ApiFixture.Admin, me.Username);
        Assert.Equal(ApiFixture.AdminId, me.Id);
    }

    [Fact]
    public async Task Me_has_the_username_and_the_notification_email_apart()
    {
        var admin = await api.AsAsync(ApiFixture.Admin);

        var me = await admin.ReadAsync<UserRow>(ApiRoutes.Me);
        Assert.Equal("admin", me.Username);
        Assert.Equal("admin@shipment.local", me.Email);
        Assert.Equal("admin", me.Role);
        Assert.Equal(UserStatus.Active, me.Status);

        Assert.Contains(await admin.ListAsync<UserRow>(ApiRoutes.Users), u =>
            u.Username == "admin"
        );
    }

    private static Task<HttpResponseMessage> SignInAsync(
        HttpClient browser,
        string username,
        string password
    ) =>
        browser.PostAsync(
            "/auth/login",
            new FormUrlEncodedContent(
                new Dictionary<string, string> { ["username"] = username, ["password"] = password }
            ),
            Ct
        );
}
