using Shipment.Application.Common;
using Shipment.Domain.Common;
using Shipment.Domain.Crm;

namespace Shipment.Application.Crm;

/// <summary>What the pickup point forms share: the tidy values or the refusal.</summary>
internal static class PickupPointInput
{
    public const string Entity = "Pickup point";

    public static Result<(string Name, Place Place)> Check(
        string? name,
        string? addressLine,
        string? city,
        string? postcode,
        decimal latitude,
        decimal longitude,
        int opensMinute,
        int closesMinute
    )
    {
        var cleanName = Text.Clean(name);
        if (cleanName is null)
            return Error.Validation("Pickup point name is required.");
        var place = Inputs.Place(addressLine, city, postcode, latitude, longitude);
        if (place.Error is { } error)
            return error;
        if (!PickupPoint.ValidHours(opensMinute, closesMinute))
            return Error.Validation(
                "Opening hours: it must open before it closes, within one day."
            );
        return (cleanName, place.Value);
    }
}
