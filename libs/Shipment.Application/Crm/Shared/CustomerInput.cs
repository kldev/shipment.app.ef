using Shipment.Application.Common;
using Shipment.Domain.Common;

namespace Shipment.Application.Crm;

/// <summary>What the customer forms share: the tidy values or the refusal.</summary>
internal static class CustomerInput
{
    public const string Entity = "Customer";

    public static Result<(string Name, string Email, string? Phone)> Check(
        string? displayName,
        string? email,
        string? phone
    )
    {
        var name = Text.Clean(displayName);
        if (name is null)
            return Error.Validation("Customer name is required.");
        var cleanEmail = Inputs.Email(email);
        if (cleanEmail.Error is { } emailError)
            return emailError;
        var cleanPhone = Inputs.OptionalPhone(phone);
        if (cleanPhone.Error is { } phoneError)
            return phoneError;
        return (name, cleanEmail.Value, cleanPhone.Value);
    }
}
