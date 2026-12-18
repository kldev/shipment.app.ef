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

public static class UpdatePartner
{
    public sealed record Command(
        Guid Id,
        string Code,
        string Name,
        PartnerKind Kind,
        int CommissionBps,
        PartnerStatus Status,
        uint RowVersion
    );

    public sealed record Request(
        string Code,
        string Name,
        PartnerKind Kind,
        int CommissionBps,
        PartnerStatus Status,
        uint RowVersion
    );

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiRoutes.Partner, Endpoint)
            .WithName("Update partner")
            .WithSummary("Edit a partner; the same values are a no-op")
            .ProducesRefusals();

    private static async Task<Results<Ok<Saved>, ProblemHttpResult>> Endpoint(
        Guid partnerId,
        Request request,
        Handler handler,
        CancellationToken ct
    ) =>
        ApiResults.Ok(
            (
                await handler.Handle(
                    new Command(
                        partnerId,
                        request.Code,
                        request.Name,
                        request.Kind,
                        request.CommissionBps,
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
            var input = PartnerInput.Check(command.Code, command.Name, command.CommissionBps);
            if (input.Error is { } invalid)
                return invalid;
            var (code, name) = input.Value;

            await using var db = await factory.CreateDbContextAsync(ct);
            var partner = await db.Partners.FindAsync([command.Id], ct);
            if (partner is null)
                return Error.NotFound("Partner not found.");
            if (!db.Expect(partner, command.RowVersion))
                return Error.Stale(PartnerInput.Entity);
            if (await db.Partners.AnyAsync(p => p.Code == code && p.Id != command.Id, ct))
                return Error.Conflict("Another partner already uses this code.");
            if (!partner.Update(code, name, command.Kind, command.CommissionBps, command.Status))
                return partner.Version;
            return await db.SaveAsync(PartnerInput.Entity, ct) is { Error: { } error }
                ? error
                : partner.Version;
        }
    }
}
