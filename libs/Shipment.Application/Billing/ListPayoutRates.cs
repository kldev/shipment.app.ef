using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Billing;
using Shipment.Persistence;

namespace Shipment.Application.Billing;

public sealed record PayoutRateRow(
    string VehicleType,
    long BaseMinor,
    long PerKmMinor,
    string Currency
);

public static class ListPayoutRates
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.BillingPayoutRates, Endpoint)
            .WithName("Get payout rates")
            .WithSummary("What a courier earns per delivery by vehicle");

    private static Task<IReadOnlyList<PayoutRateRow>> Endpoint(
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<PayoutRateRow>> Handle(CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .PayoutRates.Join(
                    db.VehicleTypes,
                    r => r.VehicleType,
                    v => v.Code,
                    (r, v) => new { r, v.SortOrder }
                )
                .OrderBy(x => x.SortOrder)
                .Select(x => new PayoutRateRow(
                    x.r.VehicleType,
                    x.r.BaseMinor,
                    x.r.PerKmMinor,
                    LedgerEntry.Currency
                ))
                .ToListAsync(ct);
        }
    }
}
