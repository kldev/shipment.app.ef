using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Catalog;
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
            if (Validate(command) is { } invalid)
                return invalid;

            await using var db = await factory.CreateDbContextAsync(ct);
            var existing = await db
                .Orders.AsNoTracking()
                .Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == command.Id, ct);
            if (existing is not null)
                return AnswerAgain(existing, command);

            var loaded = await LoadPlacesAsync(db, command, ct);
            if (loaded.Error is { } refused)
                return refused;
            var (customer, address, point) = loaded.Value;
            var products = await LoadProductsAsync(db, command, point.PartnerId, ct);
            if (products.Error is { } unavailable)
                return unavailable;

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
                DropoffAt(customer, address),
                PickupFrom(point),
                command.Lines.Select(l => (Copy(products.Value[l.ProductId]), l.Quantity)).ToList(),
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

        private static Error? Validate(Command command)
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
            return null;
        }

        /// <summary>The same id again (ADR 0009): the first answer for the same order, a conflict for another one.</summary>
        private static Result<PlacedOrder> AnswerAgain(Order existing, Command command) =>
            existing.Same(
                command.CustomerId,
                command.AddressId,
                command.PickupPointId,
                command.Lines.Select(l => (l.ProductId, l.Quantity)).ToList(),
                command.TipPercent
            )
                ? new PlacedOrder(existing.Code, existing.Version)
                : Error.Conflict("This id is already used by another order.");

        private sealed record Places(Customer Customer, CustomerAddress Address, PickupPoint Point);

        /// <summary>Who orders, where to and where from, or a refusal: the first one that does not fit.</summary>
        private static async Task<Result<Places>> LoadPlacesAsync(
            ShipmentDbContext db,
            Command command,
            CancellationToken ct
        )
        {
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
            return new Places(customer, address, point);
        }

        /// <summary>The ordered products by id, or a refusal that names the ones the partner does not sell now.</summary>
        private static async Task<Result<Dictionary<Guid, Product>>> LoadProductsAsync(
            ShipmentDbContext db,
            Command command,
            Guid partnerId,
            CancellationToken ct
        )
        {
            var ids = command.Lines.Select(l => l.ProductId).ToList();
            var products = await db
                .Products.AsNoTracking()
                .Where(p => ids.Contains(p.Id) && p.PartnerId == partnerId)
                .ToDictionaryAsync(p => p.Id, ct);
            var missing = ids.Select(id => products.GetValueOrDefault(id))
                .Where(p => p is not { ListedAvailable: true })
                .Select(p => p?.Name ?? "an unknown product")
                .Order(StringComparer.Ordinal)
                .ToList();
            return missing.Count > 0
                ? Error.Validation(
                    $"Not available from this partner: {string.Join(", ", missing)}."
                )
                : products;
        }

        private static OrderDropoff DropoffAt(Customer customer, CustomerAddress address) =>
            new(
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
            );

        private static OrderPickup PickupFrom(PickupPoint point) =>
            new(
                point.PartnerId,
                point.Partner.Name,
                point.Id,
                point.Name,
                point.AddressLine,
                point.Latitude,
                point.Longitude
            );

        private static OrderProduct Copy(Product product) =>
            new(
                product.Id,
                product.Sku,
                product.Name,
                product.PriceMinor,
                product.WeightG,
                product.SizeClass,
                product.AgeRestricted
            );
    }
}
