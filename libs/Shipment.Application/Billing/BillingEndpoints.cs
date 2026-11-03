using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shipment.Application.Http;

namespace Shipment.Application.Billing;

/// <summary>The billing context: the money of an order, simulated, in an append-only ledger; booked by the runner (ADR 0007).</summary>
internal sealed class BillingEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags(ApiTags.Billing);

        ListLedgerEntries.Map(group);
        GetOrderBilling.Map(group);
        GetDailySummary.Map(group);
        GetPartnerBalances.Map(group);
        GetCourierPayouts.Map(group);
        ListPayoutRates.Map(group);
    }
}
