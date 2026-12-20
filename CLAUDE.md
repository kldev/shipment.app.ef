# CLAUDE.md

Shipment: a delivery operator's back office, like Glovo. A modular monolith on .NET 11, EF Core and PostgreSQL, with
Blazor and a REST API in one host. It runs locally only, on Docker Compose.

## Steps

1. **Spec.** For a feature, read its spec in `docs/specs/`. If there is none, or it is a `draft`, write or finish it from
   `_template.md` and stop for the author's approval. Never answer its open questions yourself. A fix or a refactoring
   that keeps the behaviour needs no spec.
2. **Context.** Find symbols and callers with the MCP server `cwm-roslyn-navigator` instead of reading whole files.
   Open an ADR only when you touch its decision (index: `docs/adr/README.md`).
3. **Code.** Follow the closest existing slice. A decision with real alternatives gets a new ADR.
4. **Test.** Before a commit: only the touched groups, `./verify <group>`; the hook checks the format. Before a push, a PR
   or a merge: `./verify all`, `dotnet csharpier check .` and `./scripts/inspect-code.sh` (0 findings).
5. **Docs.** A change of behaviour updates its spec in the same commit. Tick a criterion only after its proof has passed.

## Commands

Each script is there for bash and for PowerShell: `./start.ps1`, `./verify.ps1`, `./scripts/inspect-code.ps1` take the
same arguments (`-y`, `-NoBuild` for the switches). Tests need Docker, and the group `browser` needs Chrome.

```bash
cp .env.sample .env                         # once
./start.sh <build|start|stop|clean>         # everything; the app is on http://127.0.0.1:5400 (PowerShell: ./start.ps1)
docker compose up -d --build                # the same as build and start
docker compose run --rm --build migrator    # only migrations and demo data
docker compose stop web runner              # frees port 5400 for dotnet run
dotnet run --project apps/Shipment.Web      # host; needs postgres and rabbitmq from compose
dotnet run --project apps/Shipment.Runner   # runner; the same

./verify <group>                            # domain, schema, web, emails, architecture, runner or a module; no argument lists them
dotnet test --project tests/Shipment.Tests -- --filter-class Shipment.Tests.<Folder>.<Class>
dotnet csharpier format .
```

## Rules that always hold

- Everything in the repository is in English: UI texts, docs, comments, SQL messages.
- Dependencies: `apps/*` → `libs/Shipment.Application` → `Shipment.Persistence` → `Shipment.Domain`. Business rules live
  in the domain and the slices, never in a page, an endpoint or a message handler.
- A module reads its own and lower modules' data. A reaction in another module goes through the outbox and the runner.
- The schema changes only through EF Core migrations.
- Warnings are errors. Package versions go in `Directory.Packages.props`.
- The docs are complete in the repository: they never point to a file outside it.

Details load from `.claude/rules/` with the files they are about: slices, database, web, tests, docs.

## Where to look

| Question | File |
|---|---|
| Goals, non-goals, state | `PRODUCT.md` |
| What a feature must do | `docs/specs/README.md` |
| Modules, their order, lifecycle, events | `docs/domain.md` |
| Repository layout, request flow, roles, schema | `docs/design.md` |
| Why it is built this way | `docs/adr/README.md` |
