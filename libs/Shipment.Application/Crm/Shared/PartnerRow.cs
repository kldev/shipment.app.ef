using Shipment.Domain.Crm;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public sealed record PartnerRow(
    Guid Id,
    string Code,
    string Name,
    PartnerKind Kind,
    int CommissionBps,
    PartnerStatus Status,
    int ActivePickupPoints,
    DateTimeOffset CreatedAt,
    uint RowVersion
);

internal static class PartnerRows
{
    // Filter and order the entities first: a positional record in the projection cannot be ordered by in SQL.
    public static IQueryable<PartnerRow> Of(ShipmentDbContext db, IQueryable<Partner> partners) =>
        partners.Select(p => new PartnerRow(
            p.Id,
            p.Code,
            p.Name,
            p.Kind,
            p.CommissionBps,
            p.Status,
            db.PickupPoints.Count(pp =>
                pp.PartnerId == p.Id && pp.Status == PickupPointStatus.Active
            ),
            p.CreatedAt,
            p.Version
        ));
}
