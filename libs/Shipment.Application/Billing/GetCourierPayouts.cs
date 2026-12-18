using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

public sealed record CourierPayoutRow(
    Guid CourierId,
    string? DisplayName,
    string? VehicleType,
    int Deliveries,
    long DistanceM,
    long PayoutMinor,
    long? BaseMinor,
    long? PerKmMinor,
    long TipMinor,
    string Currency
);

/// <summary>What each courier earned in the period: deliveries, kilometres, payout, and the tips customers left.</summary>
public static class GetCourierPayouts
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.BillingCourierPayouts, Endpoint)
            .WithName("Get courier payouts")
            .WithSummary("What each courier earned in the period");

    private static Task<IReadOnlyList<CourierPayoutRow>> Endpoint(
        DateOnly from,
        DateOnly to,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(from, to, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<CourierPayoutRow>> Handle(
            DateOnly from,
            DateOnly to,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var entries = await db
                .LedgerEntries.AsNoTracking()
                .BookedBetween(from, to)
                .ToListAsync(ct);
            var payouts = entries
                .Where(e => e is { Kind: EntryKind.Payout, CourierId: not null })
                .ToList();
            var ids = payouts.Select(e => e.CourierId!.Value).Distinct().ToList();
            var couriers = await db
                .Couriers.AsNoTracking()
                .Where(c => ids.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, ct);
            var rates = await db
                .PayoutRates.AsNoTracking()
                .ToDictionaryAsync(r => r.VehicleType, ct);
            return payouts
                .GroupBy(e => e.CourierId!.Value)
                .Select(g =>
                {
                    var courier = couriers.GetValueOrDefault(g.Key);
                    var rate = courier is null
                        ? null
                        : rates.GetValueOrDefault(courier.VehicleType);
                    return new CourierPayoutRow(
                        g.Key,
                        courier?.DisplayName,
                        courier?.VehicleType,
                        g.Count(),
                        g.Sum(e => e.Basis ?? 0),
                        g.Sum(e => e.AmountMinor),
                        rate?.BaseMinor,
                        rate?.PerKmMinor,
                        entries
                            .Where(e => e.Kind == EntryKind.Tip && e.CourierId == g.Key)
                            .Sum(e => e.AmountMinor),
                        LedgerEntry.Currency
                    );
                })
                .OrderByDescending(c => c.PayoutMinor)
                .ToList();
        }
    }
}
