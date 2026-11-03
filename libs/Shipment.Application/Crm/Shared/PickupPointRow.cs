using Shipment.Domain.Crm;

namespace Shipment.Application.Crm;

public sealed record PickupPointRow(
    Guid Id,
    Guid PartnerId,
    string PartnerName,
    PartnerKind PartnerKind,
    PartnerStatus PartnerStatus,
    string Name,
    string AddressLine,
    string City,
    string Postcode,
    decimal Latitude,
    decimal Longitude,
    int OpensMinute,
    int ClosesMinute,
    PickupPointStatus Status,
    bool IsOpenNow,
    DateTimeOffset CreatedAt,
    uint RowVersion
);

internal static class PickupPointRows
{
    extension(IQueryable<PickupPoint> points)
    {
        /// <summary>Open now in the operator's zone: the point and its partner active, the minute within the hours.</summary>
        public IQueryable<PickupPointRow> ToRows(int minute) =>
            points.Select(pp => new PickupPointRow(
                pp.Id,
                pp.PartnerId,
                pp.Partner.Name,
                pp.Partner.Kind,
                pp.Partner.Status,
                pp.Name,
                pp.AddressLine,
                pp.City,
                pp.Postcode,
                pp.Latitude,
                pp.Longitude,
                pp.OpensMinute,
                pp.ClosesMinute,
                pp.Status,
                pp.Status == PickupPointStatus.Active
                    && pp.Partner.Status == PartnerStatus.Active
                    && minute >= pp.OpensMinute
                    && minute < pp.ClosesMinute,
                pp.CreatedAt,
                pp.Version
            ));
    }
}
