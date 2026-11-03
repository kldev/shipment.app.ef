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

public static class UpdatePickupPoint
{
    public sealed record Command(
        Guid Id,
        string Name,
        string AddressLine,
        string City,
        string Postcode,
        decimal Latitude,
        decimal Longitude,
        int OpensMinute,
        int ClosesMinute,
        PickupPointStatus Status,
        uint RowVersion
    );

    public sealed record Request(
        string Name,
        string AddressLine,
        string City,
        string Postcode,
        decimal Latitude,
        decimal Longitude,
        int OpensMinute,
        int ClosesMinute,
        PickupPointStatus Status,
        uint RowVersion
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.PickupPoint, Endpoint)
            .WithName("Update pickup point")
            .WithSummary("Edit a pickup point; a closed one takes no new orders")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid pickupPointId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(
                    new Command(
                        pickupPointId,
                        request.Name,
                        request.AddressLine,
                        request.City,
                        request.Postcode,
                        request.Latitude,
                        request.Longitude,
                        request.OpensMinute,
                        request.ClosesMinute,
                        request.Status,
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
            var input = PickupPointInput.Check(
                command.Name,
                command.AddressLine,
                command.City,
                command.Postcode,
                command.Latitude,
                command.Longitude,
                command.OpensMinute,
                command.ClosesMinute
            );
            if (input.Error is { } invalid)
                return invalid;
            var (name, place) = input.Value;

            await using var db = await factory.CreateDbContextAsync(ct);
            var point = await db.PickupPoints.FindAsync([command.Id], ct);
            if (point is null)
                return Error.NotFound("Pickup point not found.");
            if (!db.Expect(point, command.RowVersion))
                return Error.Stale(PickupPointInput.Entity);
            if (
                !point.Update(
                    name,
                    place,
                    command.OpensMinute,
                    command.ClosesMinute,
                    command.Status
                )
            )
                return point.Version;
            return await db.SaveAsync(PickupPointInput.Entity, ct) is { Error: { } error }
                ? error
                : point.Version;
        }
    }
}
