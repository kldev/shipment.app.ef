using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

/// <summary>The admin moves the courier on the map, for the courier's phone. No row version: the latest wins.</summary>
public static class SetCourierPosition
{
    public sealed record Command(Guid Id, decimal Latitude, decimal Longitude);

    public sealed record Request(decimal Latitude, decimal Longitude);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.CourierPosition, Endpoint)
            .WithName("Change courier position")
            .WithSummary("Move a courier on the map (for the courier's phone); the latest wins")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid courierId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(
                    new Command(courierId, request.Latitude, request.Longitude),
                    ct
                )
            ).AsSaved()
        );

    public sealed class Handler(
        IDbContextFactory<ShipmentDbContext> factory,
        TimeProvider time,
        ICurrentActor actor
    ) : IHandler
    {
        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
            var (latitude, longitude) = (
                Text.Coordinate(command.Latitude),
                Text.Coordinate(command.Longitude)
            );
            if (!Text.IsPlace(latitude, longitude))
                return Error.Validation(
                    "Pick the place on the map: latitude -90..90, longitude -180..180."
                );
            // The latest position simply wins: one UPDATE, no row version (a shift change meanwhile is no conflict).
            var (now, by) = (time.GetUtcNow(), actor.UserId);
            await using var db = await factory.CreateDbContextAsync(ct);
            var moved = await db
                .Couriers.Where(c => c.Id == command.Id)
                .ExecuteUpdateAsync(
                    set =>
                        set.SetProperty(c => c.LastLatitude, latitude)
                            .SetProperty(c => c.LastLongitude, longitude)
                            .SetProperty(c => c.LastPositionAt, now)
                            .SetProperty(c => c.ModifiedAt, now)
                            .SetProperty(c => c.ModifiedBy, by),
                    ct
                );
            if (moved == 0)
                return Error.NotFound("Courier not found.");
            return await db
                .Couriers.Where(c => c.Id == command.Id)
                .Select(c => c.Version)
                .FirstAsync(ct);
        }
    }
}
