using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Shipment.Persistence;

public static class PersistenceSetup
{
    /// <summary>The migrations' own table, outside the modules' schemas.</summary>
    private const string MigrationsHistoryTable = "__ef_migrations_history";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// One data source per process and a scoped DbContext factory: Blazor circuits live long, so every operation makes
        /// its own short context. No Kerberos on the shared server - without GssEncryptionMode.Disable Npgsql probes GSS
        /// first and logs a missing libgssapi_krb5 in the aspnet image.
        /// </summary>
        public IServiceCollection AddShipmentDatabase(
            string connectionString,
            string applicationName
        )
        {
            // Built by the container, so the host closes the pool when it stops; an instance it is given it never disposes.
            services.AddSingleton<NpgsqlDataSource>(_ =>
                new NpgsqlDataSourceBuilder(connectionString)
                {
                    ConnectionStringBuilder =
                    {
                        ApplicationName = applicationName,
                        GssEncryptionMode = GssEncryptionMode.Disable,
                    },
                }.Build()
            );
            services.AddScoped<AuditInterceptor>();
            services.AddDbContextFactory<ShipmentDbContext>(
                (sp, options) =>
                    options
                        .UseShipmentNpgsql(sp.GetRequiredService<NpgsqlDataSource>())
                        .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()),
                ServiceLifetime.Scoped
            );
            return services;
        }
    }

    extension(DbContextOptionsBuilder options)
    {
        public DbContextOptionsBuilder UseShipmentNpgsql(NpgsqlDataSource dataSource) =>
            options
                .UseNpgsql(dataSource, npgsql =>
                    npgsql.MigrationsHistoryTable(MigrationsHistoryTable, "public")
                )
                .UseSnakeCaseNamingConvention();
    }
}
