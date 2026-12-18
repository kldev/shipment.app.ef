using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Messaging.Contracts;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

/// <summary>Before the store starts packing, with a reason the customer reads; billing refunds in full.</summary>
public static class CancelOrder
{
    public sealed record Command(Guid Id, string Reason, uint RowVersion);

    public sealed record Request(string Reason, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.OrderCancel, Endpoint)
            .WithName("Cancel order")
            .WithSummary("Cancel an order the store has not started packing")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid orderId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(new Command(orderId, request.Reason, request.RowVersion), ct)
            ).AsSaved()
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        private const string OrderName = "Order";

        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
            var reason = Text.Clean(command.Reason);
            if (reason is null)
                return Error.Validation("Say why the order is cancelled - the customer reads it.");
            await using var db = await factory.CreateDbContextAsync(ct);
            var order = await db.Orders.FindAsync([command.Id], ct);
            if (order is null)
                return Error.NotFound("Order not found.");
            if (!db.Expect(order, command.RowVersion))
                return Error.Stale(OrderName);
            var now = time.GetUtcNow();
            if (order.Cancel(reason, now).Error is { } refused)
                return refused;
            db.Enqueue(new OrderCancelled(order.Id, reason), now);
            return await db.SaveAsync(OrderName, ct) is { Error: { } error }
                ? error
                : order.Version;
        }
    }
}
