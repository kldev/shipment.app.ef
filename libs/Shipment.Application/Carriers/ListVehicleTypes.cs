using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

public sealed record VehicleTypeRow(
    string Code,
    string Name,
    int MaxLoadG,
    SizeClass MaxSizeClass,
    int MaxDistanceM,
    int AvgSpeedKmh,
    bool NeedsLicence,
    int SortOrder
);

public static class ListVehicleTypes
{
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiRoutes.VehicleTypes, Endpoint)
            .WithName("Get vehicle types")
            .WithSummary("Bike, car and van with their limits");

    private static Task<IReadOnlyList<VehicleTypeRow>> Endpoint(
        Handler handler,
        CancellationToken ct
    ) => handler.Handle(ct);

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<IReadOnlyList<VehicleTypeRow>> Handle(CancellationToken ct = default)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return await db
                .VehicleTypes.OrderBy(v => v.SortOrder)
                .Select(v => new VehicleTypeRow(
                    v.Code,
                    v.Name,
                    v.MaxLoadG,
                    v.MaxSizeClass,
                    v.MaxDistanceM,
                    v.AvgSpeedKmh,
                    v.NeedsLicence,
                    v.SortOrder
                ))
                .ToListAsync(ct);
        }
    }
}
