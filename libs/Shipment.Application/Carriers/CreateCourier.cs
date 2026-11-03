using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Carriers;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

public static class CreateCourier
{
    public sealed record Command(
        Guid Id,
        string DisplayName,
        string Phone,
        string Email,
        string VehicleType,
        string? VehiclePlate = null
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.Couriers, Endpoint)
            .WithName("Create courier")
            .WithSummary("Add a courier, off shift; a car or a van needs its plate")
            .ProducesRefusals();

    private static async Task<Results<Created<Saved>, ProblemHttpResult>> Endpoint(
        Command request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Created(
            (await handler.Handle(request, ct)).AsSaved(),
            $"{ApiRoutes.Couriers}/{request.Id}"
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public Task<Result<uint>> Handle(Command command, CancellationToken ct = default) =>
            Races.OnceMoreOnConflictAsync(() => HandleOnceAsync(command, ct));

        private async Task<Result<uint>> HandleOnceAsync(Command command, CancellationToken ct)
        {
            if (command.Id == Guid.Empty)
                return Error.Validation("Courier id is required.");
            await using var db = await factory.CreateDbContextAsync(ct);
            var input = await CourierInput.CheckAsync(
                db,
                command.DisplayName,
                command.Phone,
                command.Email,
                command.VehicleType,
                command.VehiclePlate,
                ct
            );
            if (input.Error is { } invalid)
                return invalid;
            var data = input.Value;

            if (await db.Couriers.FindAsync([command.Id], ct) is { } existing)
                return existing.Same(data)
                    ? existing.Version
                    : Error.Conflict("This id is already used by another courier.");
            if (await db.Couriers.AnyAsync(c => c.Email == data.Email, ct))
                return Error.Conflict("Another courier already uses this e-mail.");

            var courier = new Courier(command.Id, data);
            db.Couriers.Add(courier);
            return await db.SaveAsync(CourierInput.Entity, ct) is { Error: { } error }
                ? error
                : courier.Version;
        }
    }
}
