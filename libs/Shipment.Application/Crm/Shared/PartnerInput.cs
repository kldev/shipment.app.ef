using System.Text.RegularExpressions;
using Shipment.Domain.Common;
using Shipment.Domain.Crm;

namespace Shipment.Application.Crm;

/// <summary>What the partner forms share: the tidy values or the refusal.</summary>
internal static partial class PartnerInput
{
    public const string Entity = "Partner";

    public static Result<(string Code, string Name)> Check(
        string? code,
        string? name,
        int commissionBps
    )
    {
        var cleanName = Text.Clean(name);
        if (cleanName is null)
            return Error.Validation("Partner name is required.");
        var cleanCode = Text.Clean(code)?.ToUpperInvariant();
        if (cleanCode is null || !PartnerCode().IsMatch(cleanCode))
            return Error.Validation("Partner code must be 2 to 12 letters or digits.");
        if (commissionBps is < 0 or > Partner.MaxCommissionBps)
            return Error.Validation("Commission must be between 0 and 50 %.");
        return (cleanCode, cleanName);
    }

    [GeneratedRegex("^[A-Z0-9]{2,12}$")]
    private static partial Regex PartnerCode();
}
