using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Persistence;

namespace Shipment.Application.Platform;

public static class ListUsers
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Users, Endpoint)
            .WithName("Get users")
            .WithSummary("The operator's people");

    private static Task<IReadOnlyList<UserRow>> Endpoint(Handler handler, CancellationToken ct) =>
        handler.Handle(ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<UserRow>> Handle(CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db.Users.OrderBy(u => u.DisplayName).Select(UserRows.Row).ToListAsync(ct);
        }
    }
}
