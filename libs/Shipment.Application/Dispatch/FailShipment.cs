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

/// <summary>The delivery did not happen; it ends the order (billing refunds it). The courier is free again.</summary>
public static class FailShipment
{
    public sealed record Command(Guid Id, string Reason, uint RowVersion);

    public sealed record Request(string Reason, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.ShipmentFail, Endpoint)
            .WithName("Fail shipment")
            .WithSummary("The delivery did not happen; it ends the order")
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
                    new Command(shipmentId, request.Reason, request.RowVersion),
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
            var reason = Text.Clean(command.Reason);
            if (reason is not { Length: <= 500 })
                return Error.Validation("Say why the delivery failed (up to 500 characters).");
            await using var db = await factory.CreateDbContextAsync(ct);
            var shipment = await db.Shipments.FindAsync([command.Id], ct);
            if (shipment is null)
                return Error.NotFound("Shipment not found.");
            if (!db.Expect(shipment, command.RowVersion))
                return Error.Stale(ShipmentName);
            var now = time.GetUtcNow();
            if (shipment.Fail(reason, now).Error is { } refused)
                return refused;
            await ShipmentChanges.ReleaseCourierAsync(db, shipment.CourierId, ct);
            db.Enqueue(ShipmentChanges.StatusChanged(shipment, reason), now);
            return await db.SaveAsync(ShipmentName, ct) is { Error: { } error }
                ? error
                : shipment.Version;
        }
    }
}
