using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Domain.Crm;
using Shipment.Domain.Ordering;
using Shipment.Messaging.Contracts;
using Shipment.Persistence;

namespace Shipment.Application.Ordering;

public sealed record PlacedOrder(string Code, uint RowVersion);

/// <summary>
/// Places an order for a customer (the admin acts for the customer, ADR 0006). The id comes from the page (ADR 0009):
/// the same order again answers as the first time, a different one under the same id is a conflict.
/// </summary>
public static class PlaceOrder
{
    public sealed record Command(
        Guid Id,
        Guid CustomerId,
        Guid AddressId,
        Guid PickupPointId,
        IReadOnlyList<Line> Lines,
        int TipPercent = 0
    );

    public sealed record Line(Guid ProductId, int Quantity);

    // POST /api/v1/orders - the id comes from the client (ADR 0009)
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.Orders, Endpoint)
            .WithName("Place order")
            .WithSummary("Place an order for a customer from one partner's open pickup point")
            .ProducesRefusals();

    private static async Task<Results<Created<PlacedOrder>, ProblemHttpResult>> Endpoint(
        Command request,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Created(await handler.Handle(request, ct), $"{ApiRoutes.Orders}/{request.Id}");

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        private const string OrderName = "Order";

        public Task<Result<PlacedOrder>> Handle(Command command, CancellationToken ct = default) =>
            Races.OnceMoreOnConflictAsync(() => HandleOnceAsync(command, ct));

        private async Task<Result<PlacedOrder>> HandleOnceAsync(
            Command command,
            CancellationToken ct
        )
        {
            if (command.Id == Guid.Empty)
                return Error.Validation("Order id is required.");
            if (command.Lines is not { Count: > 0 })
                return Error.Validation("Add at least one product.");
            // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract - a JSON body may carry null
            if (
                command.Lines.Any(l =>
                    l is null
                    || l.ProductId == Guid.Empty
                    || l.Quantity is < 1 or > OrderLine.MaxQuantity
                )
            )
                return Error.Validation("Each line needs a product and a quantity from 1 to 99.");
            if (command.Lines.Select(l => l.ProductId).Distinct().Count() != command.Lines.Count)
                return Error.Validation("Each product only once - change its quantity instead.");
            if (!Order.TipPercents.Contains(command.TipPercent))
                return Error.Validation("The tip is 0, 5 or 10 percent.");

            await using var db = await factory.CreateDbContextAsync(ct);
            var existing = await db
                .Orders.AsNoTracking()
                .Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == command.Id, ct);
            if (existing is not null)
                return existing.Same(
                    command.CustomerId,
                    command.AddressId,
                    command.PickupPointId,
                    command.Lines.Select(l => (l.ProductId, l.Quantity)).ToList(),
                    command.TipPercent
                )
                    ? new PlacedOrder(existing.Code, existing.Version)
                    : Error.Conflict("This id is already used by another order.");

            var customer = await db
                .Customers.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == command.CustomerId, ct);
            if (customer is null)
                return Error.NotFound("Customer not found.");
            var address = await db
                .CustomerAddresses.AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Id == command.AddressId && a.CustomerId == command.CustomerId,
                    ct
                );
            if (address is null)
                return Error.NotFound("This address is not one of the customer's.");
            var point = await db
                .PickupPoints.AsNoTracking()
                .Include(p => p.Partner)
                .FirstOrDefaultAsync(p => p.Id == command.PickupPointId, ct);
            if (point is null)
                return Error.NotFound("Pickup point not found.");
            if (
                point.Status != PickupPointStatus.Active
                || point.Partner.Status != PartnerStatus.Active
            )
                return Error.Validation("This pickup point takes no orders now.");

            var ids = command.Lines.Select(l => l.ProductId).ToList();
            var products = await db
                .Products.AsNoTracking()
                .Where(p => ids.Contains(p.Id) && p.PartnerId == point.PartnerId)
                .ToDictionaryAsync(p => p.Id, ct);
            var missing = command
                .Lines.Select(l => products.GetValueOrDefault(l.ProductId))
                .Where(p => p is not { ListedAvailable: true })
                .Select(p => p?.Name ?? "an unknown product")
                .Order(StringComparer.Ordinal)
                .ToList();
            if (missing.Count > 0)
                return Error.Validation(
                    $"Not available from this partner: {string.Join(", ", missing)}."
                );

            var distance = Distance.Metres(
                point.Latitude,
                point.Longitude,
                address.Latitude,
                address.Longitude
            );
            var fee = DeliveryFeeBand.FeeFor(
                await db.DeliveryFeeBands.AsNoTracking().ToListAsync(ct),
                distance
            );
            if (fee is null)
                return Error.Validation(
                    $"The address is too far from the pickup point ({distance / 1000m:0.#} km)."
                );

            var now = time.GetUtcNow();
            var order = new Order(
                command.Id,
                await db.NextOrderCodeAsync(ct),
                new OrderDropoff(
                    customer.Id,
                    customer.DisplayName,
                    address.Id,
                    address.Label,
                    address.AddressLine,
                    address.City,
                    address.Postcode,
                    address.Notes,
                    address.Latitude,
                    address.Longitude
                ),
                new OrderPickup(
                    point.PartnerId,
                    point.Partner.Name,
                    point.Id,
                    point.Name,
                    point.AddressLine,
                    point.Latitude,
                    point.Longitude
                ),
                command
                    .Lines.Select(l =>
                    {
                        var p = products[l.ProductId];
                        return (
                            new OrderProduct(
                                p.Id,
                                p.Sku,
                                p.Name,
                                p.PriceMinor,
                                p.WeightG,
                                p.SizeClass,
                                p.AgeRestricted
                            ),
                            l.Quantity
                        );
                    })
                    .ToList(),
                distance,
                fee.Value,
                command.TipPercent,
                now
            );
            db.Orders.Add(order);
            db.Enqueue(new OrderPlaced(order.Id, order.Code), now);
            return await db.SaveAsync(OrderName, ct) is { Error: { } error }
                ? error
                : new PlacedOrder(order.Code, order.Version);
        }
    }
}
