using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Domain.Ordering;
using Shipment.Messaging.Contracts;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public sealed record PickingFinished(uint RowVersion, OrderStatus Status);

/// <summary>
/// Packing done: every line decided once. Something packed -> ready and order-picked (billing captures and refunds
/// the missing lines, dispatch sends a courier); nothing -> cancelled and order-cancelled. A missing product may leave
/// the catalog at once.
/// </summary>
public static class FinishPicking
{
    public sealed record Command(Guid Id, IReadOnlyList<LinePick> Lines, uint RowVersion);

    public sealed record Request(IReadOnlyList<LinePick> Lines, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.OrderPickingFinish, Endpoint)
            .WithName("Finish picking")
            .WithSummary("Every line packed or missing; nothing packed cancels the order")
            .ProducesRefusals();

    private static async Task<Results<Ok<PickingFinished>, ProblemHttpResult>> Endpoint(
        Guid orderId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            await handler.Handle(new Command(orderId, request.Lines, request.RowVersion), ct)
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        private const string OrderName = "Order";

        public async Task<Result<PickingFinished>> Handle(
            Command command,
            CancellationToken ct = default
        )
        {
            // ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract - a JSON body may carry null
            if (command.Lines is null || command.Lines.Any(l => l is null))
                return Error.Validation("Decide every line of the order once: packed or missing.");
            // ReSharper restore ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
            await using var db = await factory.CreateDbContextAsync(ct);
            var order = await db
                .Orders.Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == command.Id, ct);
            if (order is null)
                return Error.NotFound("Order not found.");
            if (!db.Expect(order, command.RowVersion))
                return Error.Stale(OrderName);
            var now = time.GetUtcNow();
            var finished = order.FinishPicking(command.Lines, now);
            if (finished.Error is { } refused)
                return refused;

            var takeOff = command
                .Lines.Where(p => p.TakeOffCatalog)
                .Select(p => order.Lines.First(l => l.LineNo == p.LineNo))
                .Where(l => l.PickedQuantity < l.Quantity)
                .Select(l => l.ProductId)
                .ToList();
            if (takeOff.Count > 0)
                foreach (
                    var product in await db
                        .Products.Where(p => takeOff.Contains(p.Id))
                        .ToListAsync(ct)
                )
                    product.SetListed(false);

            if (finished.Value == OrderStatus.Cancelled)
                db.Enqueue(new OrderCancelled(order.Id, Order.NothingAvailable), now);
            else
                db.Enqueue(
                    new OrderPicked(
                        order.Id,
                        order.Code,
                        order
                            .Lines.Where(l => l.PickedQuantity > 0)
                            .OrderBy(l => l.LineNo)
                            .Select(l => new PickedLine(
                                l.LineNo,
                                l.ProductId,
                                l.PickedQuantity!.Value
                            ))
                            .ToList(),
                        order
                            .Lines.Where(l => l.PickedQuantity < l.Quantity)
                            .OrderBy(l => l.LineNo)
                            .Select(l => new PickedLine(
                                l.LineNo,
                                l.ProductId,
                                l.Quantity - l.PickedQuantity!.Value
                            ))
                            .ToList()
                    ),
                    now
                );
            return await db.SaveAsync(OrderName, ct) is { Error: { } error }
                ? error
                : new PickingFinished(order.Version, order.Status);
        }
    }
}
