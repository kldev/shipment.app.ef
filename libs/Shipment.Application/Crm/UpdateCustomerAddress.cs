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

public static class UpdateCustomerAddress
{
    public sealed record Command(
        Guid Id,
        string Label,
        string AddressLine,
        string City,
        string Postcode,
        decimal Latitude,
        decimal Longitude,
        string? Notes,
        bool IsDefault,
        uint RowVersion
    );

    /// <summary>An edit of an address, with the row version read.</summary>
    public sealed record Request(
        string Label,
        string AddressLine,
        string City,
        string Postcode,
        decimal Latitude,
        decimal Longitude,
        uint RowVersion,
        string? Notes = null,
        bool IsDefault = false
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.CustomerAddress, Endpoint)
            .WithName("Update customer address")
            .WithSummary(
                "Edit a delivery address; making it the default takes the flag from the old one"
            )
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid addressId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(
                    new Command(
                        addressId,
                        request.Label,
                        request.AddressLine,
                        request.City,
                        request.Postcode,
                        request.Latitude,
                        request.Longitude,
                        request.Notes,
                        request.IsDefault,
                        request.RowVersion
                    ),
                    ct
                )
            ).AsSaved()
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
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
            var customerId = await db
                .CustomerAddresses.Where(a => a.Id == command.Id)
                .Select(a => (Guid?)a.CustomerId)
                .FirstOrDefaultAsync(ct);
            if (customerId is null)
                return Error.NotFound("Address not found.");
            var customer = await db
                .Customers.Include(c => c.Addresses)
                .FirstAsync(c => c.Id == customerId, ct);
            var address = customer.Addresses.First(a => a.Id == command.Id);
            if (!db.Expect(address, command.RowVersion))
                return Error.Stale(AddressInput.Entity);
            if (!customer.UpdateAddress(address, label, place, notes, command.IsDefault))
                return address.Version;
            AddressInput.TouchCustomer(db, customer);
            return await db.SaveAsync(AddressInput.Entity, ct) is { Error: { } error }
                ? error
                : address.Version;
        }
    }
}
