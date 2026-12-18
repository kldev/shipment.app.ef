using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

/// <summary>placed -> picking; already picking is a no-op.</summary>
public static class StartPicking
{
    public sealed record Command(Guid Id, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.OrderPickingStart, Endpoint)
            .WithName("Start picking")
            .WithSummary("The store starts packing an order")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid orderId,
        VersionOf request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (await handler.Handle(new Command(orderId, request.RowVersion), ct)).AsSaved()
        );

    public sealed class Handler(
        IDbContextFactory<ShipmentDbContext> factory,
        TimeProvider time,
        ICurrentActor actor
    ) : IHandler
    {
        private const string OrderName = "Order";

        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var order = await db.Orders.FindAsync([command.Id], ct);
            if (order is null)
                return Error.NotFound("Order not found.");
            if (!db.Expect(order, command.RowVersion))
                return Error.Stale(OrderName);
            var changed = order.StartPicking(actor.UserId, time.GetUtcNow());
            if (changed.Error is { } refused)
                return refused;
            if (!changed.Value)
                return order.Version;
            return await db.SaveAsync(OrderName, ct) is { Error: { } error }
                ? error
                : order.Version;
        }
    }
}
