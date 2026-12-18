using Shipment.Domain.Billing;
using Shipment.Domain.Common;

namespace Shipment.Application.Billing;

internal static class LedgerQueries
{
    extension(IQueryable<LedgerEntry> entries)
    {
        /// <summary>The entries booked on these days, both included - the operator's days, not UTC's.</summary>
        public IQueryable<LedgerEntry> BookedBetween(DateOnly from, DateOnly to)
        {
            var (start, end) = (OperatorTime.StartOf(from), OperatorTime.StartOf(to.AddDays(1)));
            return entries.Where(e => e.BookedAt >= start && e.BookedAt < end);
        }
    }
}
