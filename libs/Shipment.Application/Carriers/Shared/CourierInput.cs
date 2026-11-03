using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

/// <summary>What the courier forms share: the tidy values or the refusal.</summary>
internal static partial class CourierInput
{
    public const string Entity = "Courier";

    public static async Task<Result<CourierData>> CheckAsync(
        ShipmentDbContext db,
        string? displayName,
        string? phone,
        string? email,
        string? vehicleType,
        string? vehiclePlate,
        CancellationToken ct
    )
    {
        var name = Text.Clean(displayName);
        if (name is null)
            return Error.Validation("Courier name is required.");
        if (vehicleType is null || !await db.VehicleTypes.AnyAsync(v => v.Code == vehicleType, ct))
            return Error.Validation("Vehicle must be a bike, a car or a van.");
        var plate = Text.Clean(Whitespace().Replace(vehiclePlate ?? "", ""))?.ToUpperInvariant();
        if (vehicleType != VehicleType.Bike && plate is null)
            return Error.Validation("A car or a van needs its registration plate.");
        var cleanEmail = Inputs.Email(email);
        if (cleanEmail.Error is { } emailError)
            return emailError;
        var cleanPhone = Text.Clean(phone);
        if (!Text.IsPhone(cleanPhone))
            return Error.Validation(
                "Phone may contain digits, spaces, brackets, dashes and a leading +."
            );
        return new CourierData(name, cleanPhone!, cleanEmail.Value, vehicleType, plate);
    }

    [GeneratedRegex(@"\s")]
    private static partial Regex Whitespace();
}
