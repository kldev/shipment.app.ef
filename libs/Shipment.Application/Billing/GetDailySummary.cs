using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

/// <summary>A day of the operator: orders paid for, charged, refunded, commission, payouts, margin and tips passed on.</summary>
public sealed record DailySummaryRow(
    DateOnly Day,
    int Orders,
    long ChargedMinor,
    long RefundedMinor,
    long CommissionMinor,
    long PayoutMinor,
    long MarginMinor,
    long TipMinor,
    string Currency
);

public static class GetDailySummary
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.BillingDailySummary, Endpoint)
            .WithName("Get daily summary")
            .WithSummary("Per day of the operator (Europe/Warsaw), both days included");

    private static Task<IReadOnlyList<DailySummaryRow>> Endpoint(
        DateOnly from,
        DateOnly to,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(from, to, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<DailySummaryRow>> Handle(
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
            return entries
                .GroupBy(e => OperatorTime.Today(e.BookedAt))
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    long Sum(params EntryKind[] kinds) =>
                        g.Where(e => kinds.Contains(e.Kind)).Sum(e => e.AmountMinor);
                    return new DailySummaryRow(
                        g.Key,
                        g.Count(e => e.Kind == EntryKind.Authorization),
                        Sum(Ledger.Captures),
                        Sum(EntryKind.Refund),
                        Sum(EntryKind.Commission),
                        Sum(EntryKind.Payout),
                        Sum(EntryKind.CaptureFee, EntryKind.Commission) - Sum(EntryKind.Payout),
                        Sum(EntryKind.Tip),
                        LedgerEntry.Currency
                    );
                })
                .ToList();
        }
    }
}
