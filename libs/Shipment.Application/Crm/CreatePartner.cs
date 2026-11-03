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

public static class CreatePartner
{
    public sealed record Command(
        Guid Id,
        string Code,
        string Name,
        PartnerKind Kind,
        int CommissionBps
    );

    // POST /api/v1/partners - the id comes from the client (ADR 0009); the same request again answers the same
    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiRoutes.Partners, Endpoint)
            .WithName("Create partner")
            .WithSummary("Add a partner")
            .ProducesRefusals();

    private static async Task<Results<Created<Saved>, ProblemHttpResult>> Endpoint(
        Command request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Created(
            (await handler.Handle(request, ct)).AsSaved(),
            $"{ApiRoutes.Partners}/{request.Id}"
        );

    public sealed class Handler(IDbContextFactory<ShipmentDbContext> factory) : IHandler
    {
        public Task<Result<uint>> Handle(Command command, CancellationToken ct = default) =>
            Races.OnceMoreOnConflictAsync(() => HandleOnceAsync(command, ct));

        private async Task<Result<uint>> HandleOnceAsync(Command command, CancellationToken ct)
        {
            if (Inputs.Required(command.Id, PartnerInput.Entity) is { } missing)
                return missing;
            var input = PartnerInput.Check(command.Code, command.Name, command.CommissionBps);
            if (input.Error is { } invalid)
                return invalid;
            var (code, name) = input.Value;

            await using var db = await factory.CreateDbContextAsync(ct);
            if (await db.Partners.FindAsync([command.Id], ct) is { } existing)
                return existing.Same(code, name, command.Kind, command.CommissionBps)
                    ? existing.Version
                    : Error.Conflict("This id is already used by another partner.");
            if (await db.Partners.AnyAsync(p => p.Code == code, ct))
                return Error.Conflict("Another partner already uses this code.");

            var partner = new Partner(command.Id, code, name, command.Kind, command.CommissionBps);
            db.Partners.Add(partner);
            return await db.SaveAsync(PartnerInput.Entity, ct) is { Error: { } error }
                ? error
                : partner.Version;
        }
    }
}
