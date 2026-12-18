# CLAUDE.md

Shipment - a delivery operator's back office like Glovo: a standard .NET 11 project on EF Core and PostgreSQL, Blazor
in one host, with Ambit's look.
What and why: `PRODUCT.md`; what a feature must do: its spec in `docs/specs/`; the domain: `docs/domain.md`; how it is
built: `docs/design.md`, `docs/adr/`. **Everything in English**: UI texts, docs, ADRs, comments, SQL messages. The docs are
complete in the repository: never point to a wiki or a file outside it.
Local only - no Kubernetes, no image workflows (ADR 0003).

## Commands

```bash
# once: cp .env.sample .env (SHIPMENT_PASSWORD - every account's password, ADR 0011)
./deploy/deploy.sh --db-only          # database + EF Core migrations + demo data on hr-local (after a new migration)
./deploy/deploy.sh                    # everything: database, roles, vhost, images, containers shipment (:5400) and shipment-runner
./deploy/remove.sh                    # frees port 5400 before dotnet run (the database stays)
dotnet run --project apps/Shipment.Web      # host on :5400 (user-secrets written by deploy.sh)
dotnet run --project apps/Shipment.Runner   # runner (appsettings.Development.json: hr-local through 127.0.0.1)
dotnet ef migrations add <Name> --project libs/Shipment.Persistence --output-dir Migrations   # after a model change

./verify <schema|platform|crm|...|web|all>   # a group per module (trait verify=<module>)
dotnet csharpier check .              # formatting (pre-commit)
./scripts/inspect-code.sh             # jb inspectcode, 0 findings (by hand, no pre-push hook)
```

Tests: xUnit v3 on Microsoft.Testing.Platform, Testcontainers (PostgreSQL 18; the schema from the migrations through
`Shipment.DbMigrator`, as in deploy.sh). While working, run the touched group (`./verify <module>` or
`-- --filter-class Shipment.Tests.<Class>`); before a commit or PR, `./verify all`. The machines have 32 GB: default
build and test settings.

## Architecture (ADR 0013, 0014)

- **Layers**: `libs/Shipment.Domain` (entities and their rules, `Result`/`Error`) → `libs/Shipment.Persistence`
  (`ShipmentDbContext`, configurations, migrations - the only source of the schema) → `libs/Shipment.Application`
  (vertical slices). Hosts are thin adapters: no rule in a page, an endpoint or a message handler.
- **Vertical slices** (ADR 0014): one operation = `libs/Shipment.Application/<Context>/<VerbNoun>.cs` with its
  `Command`/`Request`/`Filter`, `Map`, endpoint and `Handler : IHandler`; add its `Map` to `<Context>Endpoints`.
  Commands go through the domain and end in one `SaveChanges` with the outbox rows; queries return `*Row` records.
  `Shared/` only for what two slices of the context use. A slice never calls another slice's handler. No mediator.
- **Queries** are one chain in the handler, from `db.<Set>` to the `Async` call, built of `IQueryable` extension
  blocks: `WhereIf(given, predicate)` for an optional filter, a named filter (`WaitingForStore()`, `BookedBetween()`)
  when the condition has a meaning or repeats, then order and `Take`, and the projection last: `ToRows(...)`, or
  `ToRowsAsync(...)` when part of the row is computed in C#. A projection used once stays in its slice. Entities read
  and not changed: `AsNoTracking()`. No repository.
- **Program.cs** has the blocks `builder { }` and `app { }`, one line per area; the code is in `Startup/`. Extension
  methods are C# extension blocks (`extension(WebApplicationBuilder builder) { ... }`).
- **Bounded contexts = modules** (ADR 0008, `docs/domain.md`): a slice reads its own tables and lower contexts' data;
  reactions upwards via the outbox (`Outbox.Enqueue`) → runner → the reacting slice (ADR 0007).
- **One host** (ADR 0002): Blazor pages inject the slices' handlers (no HTTP to itself); the REST API
  (`IEndpointGroup` per context, routes in `ApiRoutes`, `/api/v1`, OpenAPI `/openapi/v1.json`) calls the same handlers.
  Detail pages compose cards per context (ADR 0010); ids for new aggregates come from the page
  (`Guid.CreateVersion7()`, ADR 0009). Refusals: `Error.Validation` 400, `NotFound` 404, `Conflict` 409; the page shows
  `error.Message`.
- **No tenants** (ADR 0004); everyone is an admin, sign-in with a username, e-mail for notifications (ADR 0006).
- **Look** (ADR 0005): Ambit's tokens on Tailwind v4 (`apps/Shipment.Web/Styles/app.css` → `wwwroot/css/app.css`,
  committed; `npm install` once in `apps/Shipment.Web`). Icons: add to `tools/generate-icons.py`, run it.
- **Database**: same schemas and snake_case columns as before (identity, crm, catalog, carriers, compliance, ordering,
  dispatch, tracking, billing, messaging, wolverine); enums as snake_case strings; `xmin` as the row version
  (`Saving.Expect`), `Saving.SaveAsync` turns races into 409; roles and grants in the migration `AccessRoles`; demo
  data in `apps/Shipment.DbMigrator/Seed/`.

## Conventions

- C# navigation: the MCP server `cwm-roslyn-navigator` (`.mcp.json`) - find symbols, references and callers with it
  instead of reading whole files.
- `TreatWarningsAsErrors`, central package versions (`Directory.Packages.props`), libraries by `ProjectReference`.
- Husky: pre-commit only = CSharpier + build. No pre-push hook - run `./scripts/inspect-code.sh` yourself before a push.
- Per module: tests for success, every validation, 409 version, 404; e2e in the browser with screenshots in
  `docs/screens/`.

## Specs (ADR 0012, `docs/specs/README.md`)

- Before a feature: read its spec. No spec, or status `draft`: write or finish it from `docs/specs/_template.md` and get the
  author's approval first; do not answer its open questions yourself.
- Tick a criterion only after you ran its proof and it passed. All ticked: status `done` with the date, then the table in
  `docs/specs/README.md` and the state in `PRODUCT.md`.
- A change of a finished feature updates its spec in the same commit; a fix or refactoring that keeps the behaviour does not.
