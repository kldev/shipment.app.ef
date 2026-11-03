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

public static class UpdateCustomer
{
    public sealed record Command(
        Guid Id,
        string DisplayName,
        string Email,
        string? Phone,
        uint RowVersion
    );

    public sealed record Request(string DisplayName, string Email, string? Phone, uint RowVersion);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.Customer, Endpoint)
            .WithName("Update customer")
            .WithSummary("Edit a customer")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid customerId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(
                    new Command(
                        customerId,
                        request.DisplayName,
                        request.Email,
                        request.Phone,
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
            var input = CustomerInput.Check(command.DisplayName, command.Email, command.Phone);
            if (input.Error is { } invalid)
                return invalid;
            var (name, email, phone) = input.Value;

            await using var db = await factory.CreateDbContextAsync(ct);
            var customer = await db.Customers.FindAsync([command.Id], ct);
            if (customer is null)
                return Error.NotFound("Customer not found.");
            if (!db.Expect(customer, command.RowVersion))
                return Error.Stale(CustomerInput.Entity);
            if (await db.Customers.AnyAsync(c => c.Email == email && c.Id != command.Id, ct))
                return Error.Conflict("Another customer already uses this e-mail.");
            if (!customer.Update(name, email, phone))
                return customer.Version;
            return await db.SaveAsync(CustomerInput.Entity, ct) is { Error: { } error }
                ? error
                : customer.Version;
        }
    }
}
