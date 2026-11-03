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

public static class CreatePickupPoint
{
    public sealed record Command(
        Guid Id,
        Guid PartnerId,
        string Name,
        string AddressLine,
        string City,
        string Postcode,
        decimal Latitude,
        decimal Longitude,
        int OpensMinute,
        int ClosesMinute
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.PickupPoints, Endpoint)
            .WithName("Create pickup point")
            .WithSummary("Add a pickup point to a partner")
            .ProducesRefusals();

    private static async Task<Results<Created<Saved>, ProblemHttpResult>> Endpoint(
        Command request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Created(
            (await handler.Handle(request, ct)).AsSaved(),
            $"{ApiRoutes.PickupPoints}/{request.Id}"
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public Task<Result<uint>> Handle(Command command, CancellationToken ct = default) =>
            Races.OnceMoreOnConflictAsync(() => HandleOnceAsync(command, ct));

        private async Task<Result<uint>> HandleOnceAsync(Command command, CancellationToken ct)
        {
            if (Inputs.Required(command.Id, PickupPointInput.Entity) is { } missing)
                return missing;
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
            if (await db.PickupPoints.FindAsync([command.Id], ct) is { } existing)
                return existing.Same(
                    command.PartnerId,
                    name,
                    place,
                    command.OpensMinute,
                    command.ClosesMinute
                )
                    ? existing.Version
                    : Error.Conflict("This id is already used by another pickup point.");
            if (!await db.Partners.AnyAsync(p => p.Id == command.PartnerId, ct))
                return Error.NotFound("Partner not found.");

            var point = new PickupPoint(
                command.Id,
                command.PartnerId,
                name,
                place,
                command.OpensMinute,
                command.ClosesMinute
            );
            db.PickupPoints.Add(point);
            return await db.SaveAsync(PickupPointInput.Entity, ct) is { Error: { } error }
                ? error
                : point.Version;
        }
    }
}
