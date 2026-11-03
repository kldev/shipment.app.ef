# 0003. Docker Compose, local only

Status: accepted (2026-12-20)

## Context

Shipment is a learning project. It will not run in production in 2026. Anyone should be able to
start it from the repository alone.

## Decision

- One `docker-compose.yml` with everything: PostgreSQL 18, RabbitMQ, the one-shot `migrator`, `web`
  (127.0.0.1:5400) and `runner`. Docker and `.env` are all it needs.
- `migrator` runs `Shipment.DbMigrator prepare` (migrator `shipment_migrator`: CREATEROLE, never a superuser) →
  `migrate --seed` (the EF Core migrations and the demo data) → `finish` (LOGIN for the application roles, the accounts'
  password). It is idempotent; `web` and `runner` start only after it succeeded.
- PostgreSQL and RabbitMQ are on 127.0.0.1:5433 and 5673, not on their usual ports, so a server already running on the
  machine does not collide.
- No Kubernetes, Helm, Flux or image workflows.

## Revisit when

The project is meant to be shown outside the laptop.
