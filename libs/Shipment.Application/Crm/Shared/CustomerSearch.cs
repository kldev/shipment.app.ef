using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Domain.Crm;

namespace Shipment.Application.Crm;

internal static class CustomerSearch
{
    extension(IQueryable<Customer> customers)
    {
        /// <summary>By name, e-mail or phone - also how ordering and dispatch find what belongs to a customer.</summary>
        public IQueryable<Customer> Matching(SearchTerm term)
        {
            var (pattern, digits) = term;
            return customers.Where(c =>
                EF.Functions.ILike(
                    EF.Functions.Unaccent(c.DisplayName),
                    EF.Functions.Unaccent(pattern),
                    SearchTerm.Escape
                )
                || EF.Functions.ILike(c.Email, pattern, SearchTerm.Escape)
                || digits != null
                    && c.Phone != null
                    && c.Phone.Replace(" ", "")
                        .Replace("-", "")
                        .Replace("(", "")
                        .Replace(")", "")
                        .Contains(digits)
            );
        }
    }
}
