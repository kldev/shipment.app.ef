---
paths:
  - "libs/Shipment.Persistence/**"
  - "apps/Shipment.DbMigrator/**"
---

# Database (ADR 0013, `docs/design.md`)

## A schema change

1. Change the entity and its configuration in `libs/Shipment.Persistence/Configurations/`.
2. `dotnet ef migrations add <Name> --project libs/Shipment.Persistence --output-dir Migrations`
3. Review the generated migration. New tables need grants for `shipment_api` and `shipment_runner` (see the migration
   `AccessRoles`).
4. `docker compose run --rm --build migrator`, then `./verify schema`.

## Conventions

- One schema per module, snake_case names, enums as snake_case strings, `xmin` as the row version.
- CHECK constraints (`Mapping.Check`) guard enum values, ranges and state consistency.
- Money is `bigint` grosze, coordinates are `numeric(9,6)`.
- `billing.entries` is append-only: never update or delete an entry.
- Demo data is plain SQL in `apps/Shipment.DbMigrator/Seed/`; keep it in step with the schema.
