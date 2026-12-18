using Microsoft.AspNetCore.Routing;

namespace Shipment.Application.Http;

public static class EndpointExtensions
{
    extension(IEndpointRouteBuilder app)
    {
        /// <summary>Maps every <see cref="IEndpointGroup"/> of this assembly - a new group never changes Program.cs.</summary>
        public void MapEndpoints()
        {
            var groups = typeof(IEndpointGroup)
                .Assembly.GetTypes()
                .Where(t =>
                    t.IsAssignableTo(typeof(IEndpointGroup))
                    && t is { IsInterface: false, IsAbstract: false }
                )
                // Stable order: it decides the order of operations and tags in the OpenAPI document.
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
                .Select(Activator.CreateInstance)
                .Cast<IEndpointGroup>();
            foreach (var group in groups)
                group.Map(app);
        }
    }
}
