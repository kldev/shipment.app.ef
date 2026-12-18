using Shipment.Application.Platform;

namespace Shipment.Web.Presentation;

/// <summary>The signed-in user, loaded once per circuit (the shell: sidebar, top bar, role badge).</summary>
public sealed class CurrentUser(GetMe.Handler me)
{
    private UserRow? _me;

    /// <summary>The active account of the session; null when it was deactivated meanwhile.</summary>
    public async Task<UserRow?> GetAsync(CancellationToken ct = default) =>
        _me ??= await me.Handle(ct);
}

/// <summary>Roles of the operator's people (identity.users.role).</summary>
public static class Roles
{
    public const string Admin = "admin";
    public const string Dispatcher = "dispatcher";
    public const string Courier = "courier";
}
