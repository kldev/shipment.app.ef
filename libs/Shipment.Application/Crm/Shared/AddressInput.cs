using Shipment.Application.Common;
using Shipment.Domain.Common;
using Shipment.Domain.Crm;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

/// <summary>What the address forms share: the tidy values or the refusal, and the customer's row touched.</summary>
internal static class AddressInput
{
    public const string Entity = "Address";

    public static Result<(string Label, Place Place, string? Notes)> Check(
        string? label,
        string? addressLine,
        string? city,
        string? postcode,
        decimal latitude,
        decimal longitude,
        string? notes
    )
    {
        var cleanLabel = Text.Clean(label);
        if (cleanLabel is null)
            return Error.Validation("Give the address a label, e.g. Home.");
        var place = Inputs.Place(addressLine, city, postcode, latitude, longitude);
        if (place.Error is { } error)
            return error;
        return (cleanLabel, place.Value, Text.Clean(notes));
    }

    /// <summary>
    /// An address change is a change of the customer aggregate: its row is updated too, so two changes of the default
    /// at once cannot both win (the second one's customer version is stale).
    /// </summary>
    public static void TouchCustomer(ShipmentDbContext db, Customer customer) =>
        db.Entry(customer).Property(c => c.ModifiedAt).IsModified = true;
}
