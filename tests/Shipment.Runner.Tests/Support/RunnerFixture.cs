using JasperFx.CommandLine;
using JetBrains.Annotations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shipment.Application.Common;
using Shipment.DbMigrator;
using Shipment.Domain.Common;
using Shipment.Runner.Tracking;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Shipment.Runner.Tests.Support;

/// <summary>
/// The real runner against a throw-away PostgreSQL 18 and RabbitMQ, the images of docker-compose.yml. It relays, sends
/// and receives as it does there; only OSRM is faked. Writes go through the slices' handlers, as from the host.
/// </summary>
// Created by xUnit for ICollectionFixture<RunnerFixture>.
[UsedImplicitly]
public sealed class RunnerFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string RunnerPassword = "runner-test-only";
    private const string MigratorPassword = "migrator-test-only";
    private const string Broker = "shipment";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18.6-alpine")
        .WithDatabase("postgres")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder(
        "rabbitmq:4-management-alpine"
    )
        .WithUsername(Broker)
        .WithPassword(Broker)
        .WithEnvironment("RABBITMQ_DEFAULT_VHOST", Broker)
        .Build();

    static RunnerFixture()
    {
        // The runner's Main ends in RunJasperFxCommands; this makes it start the host for the factory.
        JasperFxEnvironment.AutoStartHost = true;
        // No file watcher per host (see ApiFixture in Shipment.Tests).
        Environment.SetEnvironmentVariable("DOTNET_hostBuilder__reloadConfigOnChange", "false");
    }

    public FakeOsrm Osrm { get; } = new();

    private string AdminConnection => Connection("postgres", "postgres");

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());
        var bootstrap = new BootstrapSettings(
            "shipment",
            "shipment_migrator",
            MigratorPassword,
            new Dictionary<string, string>
            {
                ["shipment_api"] = "api-test-only",
                ["shipment_runner"] = RunnerPassword,
            },
            Password: $"Test-{Guid.NewGuid():N}"
        );
        var ct = CancellationToken.None;
        await DatabaseBootstrap.PrepareAsync(_postgres.GetConnectionString(), bootstrap, ct);
        await DatabaseBootstrap.MigrateAsync(
            Connection("shipment_migrator", MigratorPassword),
            seed: true,
            ct
        );
        await DatabaseBootstrap.FinishAsync(_postgres.GetConnectionString(), bootstrap, ct);
        StartServer();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            "ConnectionStrings:shipment",
            Connection("shipment_runner", RunnerPassword)
        );
        builder.UseSetting("RabbitMq:Host", _rabbitMq.Hostname);
        builder.UseSetting("RabbitMq:Port", $"{_rabbitMq.GetMappedPublicPort(5672)}");
        builder.UseSetting("RabbitMq:UserName", Broker);
        builder.UseSetting("RabbitMq:Password", Broker);
        builder.UseSetting("Outbox:PollInterval", "00:00:00.100");
        builder.UseSetting("Osrm:Retries", "1");
        builder.UseSetting("Simulator:Enabled", "false");
        builder.ConfigureTestServices(services =>
            services
                .AddHttpClient(OsrmClient.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Osrm)
        );
    }

    /// <summary>Calls a slice's handler in a scope of its own.</summary>
    public async Task<T> CallAsync<THandler, T>(Func<THandler, Task<T>> call)
        where THandler : IHandler
    {
        await using var scope = Services.CreateAsyncScope();
        return await call(scope.ServiceProvider.GetRequiredService<THandler>());
    }

    /// <summary>The same for a write, which must succeed; its value.</summary>
    public async Task<T> DoAsync<THandler, T>(Func<THandler, Task<Result<T>>> write)
        where THandler : IHandler
    {
        var result = await CallAsync(write);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value;
    }

    /// <summary>Reads until the runner has got there.</summary>
    public static async Task<T> EventuallyAsync<T>(
        Func<Task<T>> read,
        Func<T, bool> ready,
        string what
    )
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (true)
        {
            var value = await read();
            if (ready(value))
                return value;
            Assert.True(DateTimeOffset.UtcNow < deadline, $"Not in 30 s: {what}. Last: {value}");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Runs SQL as the superuser: to put a row in the outbox or look at one.</summary>
    public async Task<T?> SqlAsync<T>(string sql, params object[] values)
    {
        await using var connection = new NpgsqlConnection(AdminConnection);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var value in values)
            command.Parameters.AddWithValue(value);
        return await command.ExecuteScalarAsync() is T result ? result : default;
    }

    private string Connection(string username, string password) =>
        new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString())
        {
            Database = "shipment",
            Username = username,
            Password = password,
        }.ConnectionString;

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _rabbitMq.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

/// <summary>One runner for every test: they share its queue, so they run one after another.</summary>
[CollectionDefinition(Name)]
public sealed class RunnerCollection : ICollectionFixture<RunnerFixture>
{
    public const string Name = "runner";
}
