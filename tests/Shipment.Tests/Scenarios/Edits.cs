using Shipment.Application.Carriers;
using Shipment.Application.Catalog;
using Shipment.Application.Crm;

namespace Shipment.Tests.Scenarios;

/// <summary>
/// The edit a form sends for a row as it was read: nothing changed, the row's version. A test changes what it is about:
/// <c>partner.Edit() with { Name = "Other" }</c>.
/// </summary>
internal static class Edits
{
    extension(PartnerRow row)
    {
        public UpdatePartner.Request Edit() =>
            new(row.Code, row.Name, row.Kind, row.CommissionBps, row.Status, row.RowVersion);
    }

    extension(PickupPointRow row)
    {
        public UpdatePickupPoint.Request Edit() =>
            new(
                row.Name,
                row.AddressLine,
                row.City,
                row.Postcode,
                row.Latitude,
                row.Longitude,
                row.OpensMinute,
                row.ClosesMinute,
                row.Status,
                row.RowVersion
            );
    }

    extension(CustomerRow row)
    {
        public UpdateCustomer.Request Edit() =>
            new(row.DisplayName, row.Email, row.Phone, row.RowVersion);
    }

    extension(CustomerAddressRow row)
    {
        public UpdateCustomerAddress.Request Edit() =>
            new(
                row.Label,
                row.AddressLine,
                row.City,
                row.Postcode,
                row.Latitude,
                row.Longitude,
                row.RowVersion,
                row.Notes,
                row.IsDefault
            );
    }

    extension(ProductRow row)
    {
        public UpdateProduct.Request Edit() =>
            new(
                row.Sku,
                row.Name,
                row.Category,
                row.PriceMinor,
                row.WeightG,
                row.SizeClass,
                row.AgeRestricted,
                row.ListedAvailable,
                row.RowVersion,
                row.Description
            );
    }

    extension(CourierRow row)
    {
        public UpdateCourier.Request Edit() =>
            new(
                row.DisplayName,
                row.Phone,
                row.Email,
                row.VehicleType,
                row.RowVersion,
                row.VehiclePlate
            );
    }
}
