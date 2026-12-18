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

/// <summary>On shift, acting for the courier (ADR 0006); already on shift is a no-op.</summary>
public static class StartShift
{
    public sealed record Command(Guid Id, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.CourierShiftStart, Endpoint)
            .WithName("Start courier shift")
            .WithSummary("Put a courier on shift")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid courierId,
        VersionOf request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (await handler.Handle(new Command(courierId, request.RowVersion), ct)).AsSaved()
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var courier = await db.Couriers.FindAsync([command.Id], ct);
            if (courier is null)
                return Error.NotFound("Courier not found.");
            if (!db.Expect(courier, command.RowVersion))
                return Error.Stale(CourierInput.Entity);
            if (!courier.StartShift(time.GetUtcNow()))
                return courier.Version;
            return await db.SaveAsync(CourierInput.Entity, ct) is { Error: { } error }
                ? error
                : courier.Version;
        }
    }
}
