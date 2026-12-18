using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public static class CreateCustomerAddress
{
    public sealed record Command(
        Guid Id,
        Guid CustomerId,
        string Label,
        string AddressLine,
        string City,
        string Postcode,
        decimal Latitude,
        decimal Longitude,
        string? Notes,
        bool IsDefault
    );

    /// <summary>A new address; the id comes from the client (ADR 0009).</summary>
    public sealed record Request(
        Guid Id,
        string Label,
        string AddressLine,
        string City,
        string Postcode,
        decimal Latitude,
        decimal Longitude,
        string? Notes = null,
        bool IsDefault = false
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.CustomerAddresses, Endpoint)
            .WithName("Create customer address")
            .WithSummary("Add a delivery address; the first one becomes the default")
            .ProducesRefusals();

    private static async Task<Results<Created<Saved>, ProblemHttpResult>> Endpoint(
        Guid customerId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Created(
            (
                await handler.Handle(
                    new Command(
                        request.Id,
                        customerId,
                        request.Label,
                        request.AddressLine,
                        request.City,
                        request.Postcode,
                        request.Latitude,
                        request.Longitude,
                        request.Notes,
                        request.IsDefault
                    ),
                    ct
                )
            ).AsSaved(),
            ApiRoutes.CustomerAddress.Replace("{addressId:guid}", request.Id.ToString())
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public Task<Result<uint>> Handle(Command command, CancellationToken ct = default) =>
            Races.OnceMoreOnConflictAsync(() => HandleOnceAsync(command, ct));

        private async Task<Result<uint>> HandleOnceAsync(Command command, CancellationToken ct)
        {
            if (Inputs.Required(command.Id, AddressInput.Entity) is { } missing)
                return missing;
            var input = AddressInput.Check(
                command.Label,
                command.AddressLine,
                command.City,
                command.Postcode,
                command.Latitude,
                command.Longitude,
                command.Notes
            );
            if (input.Error is { } invalid)
                return invalid;
            var (label, place, notes) = input.Value;

            await using var db = await factory.CreateDbContextAsync(ct);
            if (await db.CustomerAddresses.FindAsync([command.Id], ct) is { } existing)
                return
                    existing.CustomerId == command.CustomerId && existing.Same(label, place, notes)
                    ? existing.Version
                    : Error.Conflict("This id is already used by another address.");
            var customer = await db
                .Customers.Include(c => c.Addresses)
                .FirstOrDefaultAsync(c => c.Id == command.CustomerId, ct);
            if (customer is null)
                return Error.NotFound("Customer not found.");

            var address = customer.AddAddress(command.Id, label, place, notes, command.IsDefault);
            AddressInput.TouchCustomer(db, customer);
            return await db.SaveAsync(AddressInput.Entity, ct) is { Error: { } error }
                ? error
                : address.Version;
        }
    }
}
