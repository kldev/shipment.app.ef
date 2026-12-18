using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Domain.Crm;
using Shipment.Persistence;

namespace Shipment.Application.Crm;

public static class CreateCustomer
{
    public sealed record Command(Guid Id, string DisplayName, string Email, string? Phone);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.Customers, Endpoint)
            .WithName("Create customer")
            .WithSummary("Add a customer; the e-mail is unique")
            .ProducesRefusals();

    private static async Task<Results<Created<Saved>, ProblemHttpResult>> Endpoint(
        Command request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Created(
            (await handler.Handle(request, ct)).AsSaved(),
            $"{ApiRoutes.Customers}/{request.Id}"
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public Task<Result<uint>> Handle(Command command, CancellationToken ct = default) =>
            Races.OnceMoreOnConflictAsync(() => HandleOnceAsync(command, ct));

        private async Task<Result<uint>> HandleOnceAsync(Command command, CancellationToken ct)
        {
            if (Inputs.Required(command.Id, CustomerInput.Entity) is { } missing)
                return missing;
            var input = CustomerInput.Check(command.DisplayName, command.Email, command.Phone);
            if (input.Error is { } invalid)
                return invalid;
            var (name, email, phone) = input.Value;

            await using var db = await factory.CreateDbContextAsync(ct);
            if (await db.Customers.FindAsync([command.Id], ct) is { } existing)
                return existing.Same(name, email, phone)
                    ? existing.Version
                    : Error.Conflict("This id is already used by another customer.");
            if (await db.Customers.AnyAsync(c => c.Email == email, ct))
                return Error.Conflict("Another customer already uses this e-mail.");

            var customer = new Customer(command.Id, name, email, phone);
            db.Customers.Add(customer);
            return await db.SaveAsync(CustomerInput.Entity, ct) is { Error: { } error }
                ? error
                : customer.Version;
        }
    }
}
