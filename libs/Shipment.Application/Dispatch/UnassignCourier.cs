using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

/// <summary>Before the courier has the goods: the shipment is available again and the courier free.</summary>
public static class UnassignCourier
{
    public sealed record Command(Guid Id, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.ShipmentUnassign, Endpoint)
            .WithName("Unassign courier")
            .WithSummary("Take the courier off before pickup")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid shipmentId,
        VersionOf request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (await handler.Handle(new Command(shipmentId, request.RowVersion), ct)).AsSaved()
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        private const string ShipmentName = "Shipment";

        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var shipment = await db.Shipments.FindAsync([command.Id], ct);
            if (shipment is null)
                return Error.NotFound("Shipment not found.");
            if (!db.Expect(shipment, command.RowVersion))
                return Error.Stale(ShipmentName);
            var courierId = shipment.CourierId;
            if (shipment.Unassign().Error is { } refused)
                return refused;
            await ShipmentChanges.ReleaseCourierAsync(db, courierId, ct);
            db.Enqueue(ShipmentChanges.StatusChanged(shipment), time.GetUtcNow());
            return await db.SaveAsync(ShipmentName, ct) is { Error: { } error }
                ? error
                : shipment.Version;
        }
    }
}
