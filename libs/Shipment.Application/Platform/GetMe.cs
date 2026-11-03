using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Platform;

/// <summary>The active account of the session; none when it was deactivated meanwhile.</summary>
public static class GetMe
{
    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiRoutes.Me, Endpoint).WithName("Get me").WithSummary("The signed-in admin");

    private static async Task<Results<Ok<UserRow>, NotFound>> Endpoint(
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, ICurrentActor actor)
        : IHandler
    {
        public async Task<UserRow?> Handle(CancellationToken ct = default)
        {
            if (actor.UserId is not { } id)
                return null;
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db.Users.Active().Where(u => u.Id == id).ToRows().FirstOrDefaultAsync(ct);
        }
    }
}
