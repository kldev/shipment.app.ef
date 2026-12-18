using Microsoft.Extensions.DependencyInjection;
using Shipment.Application.Common;

namespace Shipment.Application;

public static class ApplicationSetup
{
    extension(IServiceCollection services)
    {
        /// <summary>The handler of every slice; the host adds <c>ICurrentActor</c> and the database.</summary>
        public void AddShipmentApplication()
        {
            services.AddSingleton(TimeProvider.System);
            var handlers = typeof(IHandler)
                .Assembly.GetTypes()
                .Where(t =>
                    t.IsAssignableTo(typeof(IHandler))
                    && t is { IsInterface: false, IsAbstract: false }
                );
            // Scoped, as the DbContext factory and the actor they take.
            foreach (var handler in handlers)
                services.AddScoped(handler);
        }
    }
}
