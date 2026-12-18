using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shipment.Application.Common;
using Shipment.Application.Http;
using Shipment.Domain.Common;
using Shipment.Persistence;

namespace Shipment.Application.Carriers;

public static class UpdateCourier
{
    public sealed record Command(
        Guid Id,
        string DisplayName,
        string Phone,
        string Email,
        string VehicleType,
        uint RowVersion,
        string? VehiclePlate = null
    );

    public sealed record Request(
        string DisplayName,
        string Phone,
        string Email,
        string VehicleType,
        uint RowVersion,
        string? VehiclePlate = null
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.Courier, Endpoint)
            .WithName("Update courier")
            .WithSummary("Edit a courier; not the vehicle while delivering")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid courierId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(
                    new Command(
                        courierId,
                        request.DisplayName,
                        request.Phone,
                        request.Email,
                        request.VehicleType,
                        request.RowVersion,
                        request.VehiclePlate
                    ),
                    ct
                )
            ).AsSaved()
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public async Task<Result<uint>> Handle(Command command, CancellationToken ct = default)
        {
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

            var courier = await db.Couriers.FindAsync([command.Id], ct);
            if (courier is null)
                return Error.NotFound("Courier not found.");
            if (!db.Expect(courier, command.RowVersion))
                return Error.Stale(CourierInput.Entity);
            if (await db.Couriers.AnyAsync(c => c.Email == data.Email && c.Id != command.Id, ct))
                return Error.Conflict("Another courier already uses this e-mail.");
            var changed = courier.Update(data);
            if (changed.Error is { } refused)
                return refused;
            if (!changed.Value)
                return courier.Version;
            return await db.SaveAsync(CourierInput.Entity, ct) is { Error: { } error }
                ? error
                : courier.Version;
        }
    }
}
