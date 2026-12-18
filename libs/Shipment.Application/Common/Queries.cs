using System.Linq.Expressions;

namespace Shipment.Application.Common;

internal static class Queries
{
    extension<T>(IQueryable<T> query)
    {
        /// <summary>An optional filter of a list: the predicate only when the caller gave its value.</summary>
        public IQueryable<T> WhereIf(bool given, Expression<Func<T, bool>> predicate) =>
            given ? query.Where(predicate) : query;
    }
}
