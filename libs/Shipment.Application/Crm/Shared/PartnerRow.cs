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
    extension(IQueryable<Partner> partners)
    {
        /// <summary>The last step: filter and order the entities first, SQL cannot order by a positional record.</summary>
        public IQueryable<PartnerRow> ToRows(ShipmentDbContext db) =>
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
}
