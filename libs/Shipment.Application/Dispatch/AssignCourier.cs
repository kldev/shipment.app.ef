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

/// <summary>
/// Gives an available shipment to a courier from the proposals - checked again here, the page's list may be old.
/// Two admins taking the same courier at once: the second one is refused.
/// </summary>
public static class AssignCourier
{
    public sealed record Command(Guid Id, Guid CourierId, uint RowVersion);

    public sealed record Request(Guid CourierId, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.ShipmentAssign, Endpoint)
            .WithName("Assign courier")
            .WithSummary("Give the shipment to a courier from the proposals")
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
                    new Command(shipmentId, request.CourierId, request.RowVersion),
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
            if (command.CourierId == Guid.Empty)
                return Error.Validation("Choose a courier.");
            await using var db = await factory.CreateDbContextAsync(ct);
            var shipment = await db.Shipments.FindAsync([command.Id], ct);
            if (shipment is null)
                return Error.NotFound("Shipment not found.");
            if (!db.Expect(shipment, command.RowVersion))
                return Error.Stale(ShipmentName);
            if (shipment.Status != ShipmentStatus.Available)
                return Error.Conflict("The shipment already has a courier.");
            var courier = await db.Couriers.FindAsync([command.CourierId], ct);
            if (courier is null)
                return Error.NotFound("Courier not found.");
            if (
                (await Proposals.ReadAsync(db, shipment.Id, time.GetUtcNow(), ct)).All(p =>
                    p.CourierId != courier.Id
                )
            )
                return Error.Conflict(
                    "The courier cannot take this shipment now: not available, not cleared, or the vehicle is too small."
                );
            if (courier.TakeForShipment().Error is { } taken)
                return taken;
            var now = time.GetUtcNow();
            if (shipment.Assign(courier.Id, now).Error is { } refused)
                return refused;

            db.Enqueue(
                new CourierAssigned(shipment.Id, shipment.OrderId, shipment.Code, courier.Id),
                now
            );
            db.Enqueue(ShipmentChanges.StatusChanged(shipment), now);
            var saved = await db.SaveAsync(ShipmentName, ct);
            // The courier's row moved under us: someone else took them first.
            if (saved.Error is { Kind: ErrorKind.Conflict })
                return Error.Conflict("The courier is no longer available - choose another one.");
            return saved.IsSuccess ? shipment.Version : saved.Error!;
        }
    }
}
