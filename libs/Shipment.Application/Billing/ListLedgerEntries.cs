using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

public sealed record EntryRow(
    long Id,
    EntryKind Kind,
    Guid OrderId,
    string OrderCode,
    Guid PartnerId,
    Guid? ShipmentId,
    Guid? CourierId,
    int? LineNo,
    Guid? ProductId,
    int? Quantity,
    long? Basis,
    long AmountMinor,
    string Currency,
    string Description,
    DateTimeOffset BookedAt
);

public static class ListLedgerEntries
{
    public sealed record Filter(
        Guid? OrderId = null,
        Guid? ShipmentId = null,
        Guid? PartnerId = null,
        Guid? CourierId = null,
        EntryKind? Kind = null
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.BillingEntries, Endpoint)
            .WithName("Get billing entries")
            .WithSummary("The ledger as booked");

    private static Task<IReadOnlyList<EntryRow>> Endpoint(
        Guid? orderId,
        Guid? shipmentId,
        Guid? partnerId,
        Guid? courierId,
        Wire<EntryKind>? kind,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(new Filter(orderId, shipmentId, partnerId, courierId, kind?.Value), ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<EntryRow>> Handle(
            Filter? filter = null,
            CancellationToken ct = default
        )
        {
            filter ??= new Filter();
            await using var db = await factory.CreateDbContextAsync(ct);
            var entries = db.LedgerEntries.AsQueryable();
            if (filter.OrderId is { } order)
                entries = entries.Where(e => e.OrderId == order);
            if (filter.ShipmentId is { } shipment)
                entries = entries.Where(e => e.ShipmentId == shipment);
            if (filter.PartnerId is { } partner)
                entries = entries.Where(e => e.PartnerId == partner);
            if (filter.CourierId is { } courier)
                entries = entries.Where(e => e.CourierId == courier);
            if (filter.Kind is { } kind)
                entries = entries.Where(e => e.Kind == kind);
            return await entries
                .OrderBy(e => e.Id)
                .Take(1000)
                .Select(e => new EntryRow(
                    e.Id,
                    e.Kind,
                    e.OrderId,
                    e.OrderCode,
                    e.PartnerId,
                    e.ShipmentId,
                    e.CourierId,
                    e.LineNo,
                    e.ProductId,
                    e.Quantity,
                    e.Basis,
                    e.AmountMinor,
                    LedgerEntry.Currency,
                    e.Description,
                    e.BookedAt
                ))
                .ToListAsync(ct);
        }
    }
}
