using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

public sealed record PartnerBalanceRow(
    Guid PartnerId,
    string? PartnerName,
    int? CommissionBps,
    int Deliveries,
    long GoodsMinor,
    long CommissionMinor,
    long PayableMinor,
    string Currency
);

/// <summary>What each partner earned in the period (by delivery): packed goods, commission and what it is owed.</summary>
public static class GetPartnerBalances
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.BillingPartnerBalances, Endpoint)
            .WithName("Get partner balances")
            .WithSummary("What each partner earned by delivery in the period");

    private static Task<IReadOnlyList<PartnerBalanceRow>> Endpoint(
        DateOnly from,
        DateOnly to,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(from, to, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<PartnerBalanceRow>> Handle(
            DateOnly from,
            DateOnly to,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var commissions = await db
                .LedgerEntries.AsNoTracking()
                .BookedBetween(from, to)
                .Where(e => e.Kind == EntryKind.Commission)
                .ToListAsync(ct);
            var ids = commissions.Select(e => e.PartnerId).Distinct().ToList();
            var partners = await db
                .Partners.AsNoTracking()
                .Where(p => ids.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, ct);
            return commissions
                .GroupBy(e => e.PartnerId)
                .Select(g =>
                {
                    var partner = partners.GetValueOrDefault(g.Key);
                    var goods = g.Sum(e => e.Basis ?? 0);
                    var commission = g.Sum(e => e.AmountMinor);
                    return new PartnerBalanceRow(
                        g.Key,
                        partner?.Name,
                        partner?.CommissionBps,
                        g.Count(),
                        goods,
                        commission,
                        goods - commission,
                        LedgerEntry.Currency
                    );
                })
                .OrderByDescending(p => p.PayableMinor)
                .ToList();
        }
    }
}
