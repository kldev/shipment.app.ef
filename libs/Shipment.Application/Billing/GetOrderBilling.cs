using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

/// <summary>
/// The money of one order from the ledger: authorized, captured, refunded, what the customer paid in the end, the
/// partner's commission and what the partner gets, the courier's payout and the operator's margin (fee + commission -
/// payout; known once delivered); the tip, captured and passed to the courier.
/// </summary>
public sealed record OrderBillingRow(
    Guid OrderId,
    string OrderCode,
    Guid PartnerId,
    long AuthorizedMinor,
    long CapturedGoodsMinor,
    long CapturedFeeMinor,
    long CapturedTipMinor,
    long RefundedMinor,
    long PaidMinor,
    long CommissionMinor,
    long PartnerPayableMinor,
    long PayoutMinor,
    long TipMinor,
    long? MarginMinor,
    string Currency,
    int EntryCount,
    DateTimeOffset LastBookedAt
);

public static class GetOrderBilling
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.OrderBilling, Endpoint)
            .WithName("Get order billing")
            .WithSummary("The money of one order");

    private static async Task<Results<Ok<OrderBillingRow>, NotFound>> Endpoint(
        Guid orderId,
        Handler handler,
        CancellationToken ct
    ) => ApiResults.Found(await handler.Handle(orderId, ct));

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<OrderBillingRow?> Handle(Guid orderId, CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var entries = await db
                .LedgerEntries.AsNoTracking()
                .Where(e => e.OrderId == orderId)
                .ToListAsync(ct);
            return entries.Count == 0 ? null : OrderBilling(entries);
        }

        private static OrderBillingRow OrderBilling(List<LedgerEntry> entries)
        {
            long Sum(EntryKind kind) => entries.Where(e => e.Kind == kind).Sum(e => e.AmountMinor);
            var first = entries.MinBy(e => e.Id)!;
            var commissionBasis = entries
                .Where(e => e.Kind == EntryKind.Commission)
                .Sum(e => e.Basis ?? 0);
            return new OrderBillingRow(
                first.OrderId,
                first.OrderCode,
                first.PartnerId,
                Sum(EntryKind.Authorization),
                Sum(EntryKind.CaptureGoods),
                Sum(EntryKind.CaptureFee),
                Sum(EntryKind.CaptureTip),
                Sum(EntryKind.Refund),
                Sum(EntryKind.Authorization) - Sum(EntryKind.Refund),
                Sum(EntryKind.Commission),
                commissionBasis - Sum(EntryKind.Commission),
                Sum(EntryKind.Payout),
                Sum(EntryKind.Tip),
                entries.Any(e => e.Kind == EntryKind.Payout)
                    ? Sum(EntryKind.CaptureFee) + Sum(EntryKind.Commission) - Sum(EntryKind.Payout)
                    : null,
                LedgerEntry.Currency,
                entries.Count,
                entries.Max(e => e.BookedAt)
            );
        }
    }
}
