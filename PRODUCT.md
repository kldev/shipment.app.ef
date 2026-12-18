# Shipment

A delivery operator's back office, working like Glovo: partners (stores, restaurants) hand orders over at pickup
points, the store picks and packs them, a courier on a bike, in a car or in a van takes them to the customer, and the
money is settled. A standard .NET 11 project (EF Core on PostgreSQL, the rules in C#, Blazor and a REST API in one
host - ADR 0013) with Ambit's look, following CodeOpinion's DDD examples - as a **modular monolith**, not services.

This file says why and what for; each feature has its spec in [`docs/specs/`](docs/specs/README.md), and the domain is in
[`docs/domain.md`](docs/domain.md).

## What it proves

1. **An order goes from the basket to the doorstep and is settled.**
   Done when: an admin places an order for a customer, picks it for the store, assigns a courier with a fitting
   vehicle, follows the route on the map to "delivered", and billing shows charge, commission and payout.
   `./verify all`, screenshots in `docs/screens/`.
2. **Missing stock never costs the customer.**
   Done when: a line marked missing at picking is not charged, a refund is recorded and the customer gets an e-mail
   (MailPit) with what was delivered and what was refunded. `./verify ordering`, `./verify billing`
   The charge and the refund work; the e-mail will not be built (spec 007, rejected).
3. **Bounded contexts stay apart inside one process and one database.**
   Done when: each context has its own slices and schema, reactions upwards go only through the outbox and the
   runner. `./verify schema`
4. **The rules live in C#, the API is designed.**
   Done when: every write goes through a domain entity and a slice's handler, the pages and the REST API call
   the same handlers, and the schema comes from the EF Core migrations. `./verify schema`, `./verify web`

## Non-goals

Not ever:
- microservices or a database per context (ADR 0008);
- own service containers - only the shared `hr-local` stack (ADR 0003);
- an API generated instead of designed (ADR 0013).

Not yet:
- production of any kind in 2026, Kubernetes, CI image builds (ADR 0003);
- accounts for couriers, partners or customers - admins act for them (ADR 0006);
- search across the modules (the field in the top bar is a placeholder);
- a customer storefront, real payments, automatic courier assignment, batching several orders per courier;
- time zone per city, several cities, languages other than English.

## Decisions

| # | Decision | Why | Revisit when |
|---|---|---|---|
| D1 | Logic in C# on EF Core, a hand-written REST API (ADR 0013) | a standard .NET project | - |
| D2 | One host: REST API + Blazor on the same handlers (ADR 0002) | one deployment, no CORS | - |
| D3 | Local only, on `hr-local` (ADR 0003) | learning project, shared infrastructure | shown outside the laptop |
| D4 | One operator, no tenants (ADR 0004) | one city's operator | a second operator |
| D5 | Ambit's look on Tailwind (ADR 0005) | the author's product family | - |
| D6 | Username sign-in, admins only, e-mail for notifications (ADR 0006) | the admin plays every role in the demo | couriers or partners sign in |
| D7 | Outbox → runner → the reacting slice for reactions across contexts (ADR 0007) | a lower module never reads a higher one | - |
| D8 | Bounded contexts = modules of one database (ADR 0008) | CodeOpinion's boundaries without the services | - |
| D9 | Ids from the client (ADR 0009) | retries, one id across contexts | - |
| D10 | Query composition on the page (ADR 0010) | each card owned by its context | - |
| D11 | One shared password from `.env` (ADR 0011) | local learning project | anyone else uses it |
| D12 | Spec-driven development, the specs in `docs/specs/` (ADR 0012) | the author's method | - |

## State

Done: specs 001-006 - partners, customers and the catalog, couriers and compliance, orders and picking, dispatch, tracking,
billing and tips. What each one does, with its proof, is in [`docs/specs/`](docs/specs/README.md).

Under them, without a spec of their own:
- sign-in with a username (`k.lopuch`), or "Sign in as the default admin" without a password (local demo only,
  `DemoSignIn__Enabled`, on in `deploy.sh`), an 8 h session, the shell in Ambit's look (light and dark), the Users page;
- the REST API `/api/v1` with OpenAPI and Scalar (ADR 0013), and the runner that relays the outbox to RabbitMQ (ADR 0007);
- `deploy/deploy.sh` on `hr-local`, and tests on PostgreSQL 18 (`./verify`);
- the demo data of Kraków: 6 partners, 8 pickup points, 98 products, 12 customers, 10 couriers with documents.

Not built: [007 e-mails to customers](docs/specs/007-customer-emails.md), rejected on 2026-12-18. No next spec is planned.
