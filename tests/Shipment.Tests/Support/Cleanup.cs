namespace Shipment.Tests.Support;

/// <summary>SQL that puts the shared database back at the end of a test, also of a failed one.</summary>
internal sealed class Cleanup(ApiFixture api, string sql) : IAsyncDisposable
{
    public async ValueTask DisposeAsync() => await api.ExecuteAsync(sql);

    /// <summary>The host may not do this to the table until disposed, e.g. SELECT: a page that fails.</summary>
    public static async Task<IAsyncDisposable> RevokeAsync(
        ApiFixture api,
        string privilege,
        string table
    )
    {
        await api.ExecuteAsync($"REVOKE {privilege} ON {table} FROM shipment_api");
        return new Cleanup(api, $"GRANT {privilege} ON {table} TO shipment_api");
    }
}
