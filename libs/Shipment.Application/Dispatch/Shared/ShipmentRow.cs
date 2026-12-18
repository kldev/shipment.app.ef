using Microsoft.EntityFrameworkCore;
using Shipment.Domain.Common;
using Shipment.Domain.Dispatch;
using Shipment.Persistence;

namespace Shipment.Application.Dispatch;

public sealed record ShipmentRow(
    Guid Id,
    string Code,
    ShipmentStatus Status,
    Guid OrderId,
    string OrderCode,
    Guid CustomerId,
    string CustomerName,
    string PartnerName,
    Guid PickupPointId,
    string PickupPointName,
    string PickupAddressLine,
    decimal PickupLatitude,
    decimal PickupLongitude,
    string DropoffLabel,
    string DropoffAddressLine,
    string DropoffCity,
    string? DropoffNotes,
    decimal DropoffLatitude,
    decimal DropoffLongitude,
    int DistanceM,
    int ItemCount,
    int WeightG,
    SizeClass LargestSizeClass,
    string RequiredVehicle,
    string RequiredVehicleName,
    bool AgeCheckRequired,
    bool AgeChecked,
    Guid? CourierId,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AssignedAt,
    DateTimeOffset? ArrivedAtPickupAt,
    DateTimeOffset? PickedUpAt,
    DateTimeOffset? ArrivedAtCustomerAt,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset? FailedAt,
    int WaitingMinutes,
    uint RowVersion
);

internal static class ShipmentRows
{
    extension(IQueryable<Delivery> shipments)
    {
        public async Task<List<ShipmentRow>> ToRowsAsync(
            ShipmentDbContext db,
            DateTimeOffset now,
            CancellationToken ct
        )
        {
            var rows = await shipments
                .AsNoTracking()
                // A scalar subquery, not a join: the shipments keep the order the caller gave them.
                .Select(s => new
                {
                    s,
                    VehicleName = db
                        .VehicleTypes.Where(v => v.Code == s.RequiredVehicle)
                        .Select(v => v.Name)
                        .First(),
                })
                .ToListAsync(ct);
            return rows.Select(x =>
                {
                    var s = x.s;
                    return new ShipmentRow(
                        s.Id,
                        s.Code,
                        s.Status,
                        s.OrderId,
                        s.OrderCode,
                        s.CustomerId,
                        s.CustomerName,
                        s.PartnerName,
                        s.PickupPointId,
                        s.PickupPointName,
                        s.PickupAddressLine,
                        s.PickupLatitude,
                        s.PickupLongitude,
                        s.DropoffLabel,
                        s.DropoffAddressLine,
                        s.DropoffCity,
                        s.DropoffNotes,
                        s.DropoffLatitude,
                        s.DropoffLongitude,
                        s.DistanceM,
                        s.ItemCount,
                        s.WeightG,
                        s.LargestSizeClass,
                        s.RequiredVehicle,
                        x.VehicleName,
                        s.AgeCheckRequired,
                        s.AgeChecked,
                        s.CourierId,
                        s.FailureReason,
                        s.CreatedAt,
                        s.AssignedAt,
                        s.ArrivedAtPickupAt,
                        s.PickedUpAt,
                        s.ArrivedAtCustomerAt,
                        s.DeliveredAt,
                        s.FailedAt,
                        (int)
                            Math.Round(
                                ((s.DeliveredAt ?? s.FailedAt ?? now) - s.CreatedAt).TotalMinutes
                            ),
                        s.Version
                    );
                })
                .ToList();
        }
    }
}
