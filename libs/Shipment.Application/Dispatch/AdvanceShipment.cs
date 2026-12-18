using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Domain.Dispatch;
using Shipment.Messaging.Contracts;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

/// <summary>The courier's next step; delivered lets the courier go and tells billing.</summary>
public static class AdvanceShipment
{
    public sealed record Command(
        Guid Id,
        ShipmentStatus Status,
        uint RowVersion,
        bool AgeChecked = false
    );

    public sealed record Request(ShipmentStatus Status, uint RowVersion, bool AgeChecked = false);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.ShipmentAdvance, Endpoint)
            .WithName("Advance shipment")
            .WithSummary("The courier's next step; delivered needs the ID check for 18+ products")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid shipmentId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(
                    new Command(shipmentId, request.Status, request.RowVersion, request.AgeChecked),
                    ct
                )
            ).AsSaved()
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
            var now = time.GetUtcNow();
            if (shipment.Advance(command.Status, command.AgeChecked, now).Error is { } refused)
                return refused;

            db.Enqueue(ShipmentChanges.StatusChanged(shipment), now);
            if (shipment.Status == ShipmentStatus.Delivered)
            {
                await ShipmentChanges.ReleaseCourierAsync(db, shipment.CourierId, ct);
                db.Enqueue(
                    new ShipmentDelivered(
                        shipment.Id,
                        shipment.OrderId,
                        shipment.Code,
                        shipment.CourierId!.Value
                    ),
                    now
                );
            }
            return await db.SaveAsync(ShipmentName, ct) is { Error: { } error }
                ? error
                : shipment.Version;
        }
    }
}
