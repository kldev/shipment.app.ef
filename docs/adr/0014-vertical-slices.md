# 0014. One file per operation (vertical slices)

Status: accepted (2026-12-18). Replaces the "one service per bounded context" part of ADR 0013; the layers, the schema,
refusals and concurrency of ADR 0013 stay.

## Context

`libs/Shipment.Application` had one service per bounded context, and the REST API had one endpoint class per context
that called the service's methods. A service grew with every operation, and one change touched three places: the
service, its models file and the endpoint class.

## Decision

- **One operation = one file**, `libs/Shipment.Application/<Context>/<VerbNoun>.cs`: a static class with the operation's
  `Command`, `Request` or `Filter`, its `Map` and endpoint, and its `Handler`. `CreatePartner.cs` is the whole of
  "create a partner".
- **The slices live in the application library, not in the host.** Three callers share a handler: a Blazor page, the
  REST endpoint and the runner. The handlers are public because pages inject them (`@inject CreatePartner.Handler`).
  The library therefore references the ASP.NET Core framework.
- `<Context>Endpoints` (`IEndpointGroup`) only lists the slices of its context; `MapEndpoints` finds the groups.
- `<Context>/Shared/` holds what at least two slices of the context use: `*Row` records, projections, inputs.
- **A slice does not call another slice's handler.** It reads the tables it needs, or the reaction goes through the
  outbox (ADR 0007).
- **No mediator library.** `IHandler` is a marker; `AddShipmentApplication` registers every handler, scoped.
- The rules stay in `Shipment.Domain`. A handler loads, lets the domain decide and saves once.
- Refusals stay `Result`/`Error`, also for the shape of the input: the pages call the handlers without HTTP and show
  the same message.
- Schema names in the OpenAPI document are slice name + type name (`CreatePartnerCommand`); see `ApiServices`.

`Program.cs` of each host lists its areas, one line each, in the blocks `builder { }` and `app { }`; the code is in
`Startup/` as C# extension blocks.

## Consequences

Plus:
- A change of an operation is a change of one file. A new one adds a file and one line in `<Context>Endpoints`.
- A handler takes only what its operation needs.

Minus:
- More files, and a page that uses five operations injects five handlers.
- The application library knows HTTP: the price of keeping the endpoint next to its handler.
- The schema names of request bodies changed; paths, parameters and JSON did not.

## Considered

- `Features/` in the host: rejected - the runner would have to reference the host.
- MediatR, Mediator or Wolverine's `InvokeAsync` between an endpoint and its handler: rejected - they are in the same
  file, and there is no pipeline to add.
