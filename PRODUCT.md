# Shipment

A delivery operator's back office, working like Glovo: partners (stores, restaurants) hand orders over at pickup
points, the store picks and packs them, a courier on a bike, in a car or in a van takes them to the customer, and the
money is settled. A standard .NET 11 project (EF Core on PostgreSQL, the rules in C#, Blazor and a REST API in one
host - ADR 0013) with its own look on Tailwind CSS, following CodeOpinion's DDD examples - as a **modular monolith**, not services.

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
- an API generated instead of designed (ADR 0013).

Not yet:
- production of any kind in 2026, Kubernetes, CI image builds (ADR 0003);
- accounts for couriers, partners or customers - admins act for them (ADR 0006);
- search across the modules (the field in the top bar is a placeholder);
- a customer storefront, real payments, automatic courier assignment, batching several orders per courier;
- time zone per city, several cities, languages other than English.

## Decisions

Each one with its reason, and when to revisit it, is in [`docs/adr/`](docs/adr/README.md).

## State

Done: specs 001-006 - partners, customers and the catalog, couriers and compliance, orders and picking, dispatch, tracking,
billing and tips. What each one does, with its proof, is in [`docs/specs/`](docs/specs/README.md).

Under them, without a spec of their own:
- sign-in with a username (`admin`), or "Sign in as the default admin" without a password (local demo only,
  `DemoSignIn__Enabled`, on in `docker-compose.yml`), an 8 h session, the shell (light and dark), the Users page;
- the REST API `/api/v1` with OpenAPI and Scalar (ADR 0013), and the runner that relays the outbox to RabbitMQ (ADR 0007);
- `docker-compose.yml` with everything it needs, and tests on PostgreSQL 18 (`./verify`);
- the demo data of Kraków: 6 partners, 8 pickup points, 98 products, 12 customers, 10 couriers with documents.

Not built: [007 e-mails to customers](docs/specs/007-customer-emails.md), rejected on 2026-12-18. Drafts waiting for
the author: [008 dashboard](docs/specs/008-dashboard.md) and [009 search](docs/specs/009-search.md).
