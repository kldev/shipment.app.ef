using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

public static class ListCouriers
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.Couriers, Endpoint)
            .WithName("Get couriers")
            .WithSummary("Couriers with their vehicle, shift and last known position");

    private static Task<IReadOnlyList<CourierRow>> Endpoint(
        string? vehicleType,
        Wire<ShiftStatus>? shiftStatus,
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(vehicleType, shiftStatus?.Value, ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory, TimeProvider time)
        : IHandler
    {
        public async Task<IReadOnlyList<CourierRow>> Handle(
            string? vehicleType = null,
            ShiftStatus? shiftStatus = null,
            CancellationToken ct = default
        )
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var couriers = db.Couriers.AsQueryable();
            if (Text.Clean(vehicleType) is { } vehicle)
                couriers = couriers.Where(c => c.VehicleType == vehicle);
            if (shiftStatus is { } shift)
                couriers = couriers.Where(c => c.ShiftStatus == shift);
            return await CourierRows.ReadAsync(
                db,
                couriers.OrderBy(c => c.DisplayName).Take(Lists.Max),
                time.GetUtcNow(),
                ct
            );
        }
    }
}
