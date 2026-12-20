# Architecture decisions

Why Shipment is built this way, one decision per file. How it is built is in [`docs/design.md`](../design.md).

| ADR | Decision | Why | Revisit when |
|---|---|---|---|
| [0002](0002-one-host-blazor.md) | One host: REST API and Blazor on the same handlers | one deployment, no CORS | - |
| [0003](0003-local-docker-compose.md) | Local only, on Docker Compose | a learning project that starts from the repository alone | it is shown outside the laptop |
| [0004](0004-one-operator-no-tenants.md) | One operator, no tenants | one city's operator | a second operator |
| [0005](0005-look-on-tailwind.md) | The look: design tokens on Tailwind CSS | one look in both themes, no Node in the image | - |
| [0006](0006-username-sign-in-admins-only.md) | Username sign-in, admins only, e-mail for notifications | the admin plays every role in the demo | couriers or partners sign in |
| [0007](0007-runner-outbox-integration-events.md) | Outbox → runner → the reacting slice, across contexts | a lower module never reads a higher one | - |
| [0008](0008-bounded-contexts-as-database-modules.md) | Bounded contexts are modules of one database | CodeOpinion's boundaries without the services | - |
| [0009](0009-ids-from-the-client.md) | Ids from the client | retries, one id across contexts | - |
| [0010](0010-query-composition-on-the-page.md) | Query composition on the page | each card is owned by its context | - |
| [0011](0011-shared-password-outside-the-repository.md) | One shared password from `.env` | a local learning project | anyone else uses it |
| [0012](0012-spec-driven-development.md) | Spec-driven development, the specs in `docs/specs/` | the author's method | - |
| [0013](0013-ef-core-and-application-services.md) | Logic in C# on EF Core, a hand-written REST API | a standard .NET project | - |
| [0014](0014-vertical-slices.md) | One file per operation (replaces the services of 0013) | a change of an operation is a change of one file | - |
| [0015](0015-writes-to-a-lower-context.md) | A slice may change a lower context's row in its own transaction | a courier never has two shipments, and the person knows at once | `carriers` or `catalog` leaves the process |

The numbering starts at 0002; the repository has never had a 0001.

## A new decision

1. Write an ADR when there were real alternatives and the choice is expensive to reverse.
2. Copy [`_template.md`](_template.md) to `NNNN-slug.md` with the next number. Status: `proposed`.
3. The author accepts it: status `accepted` with the date, and a row in the table above.
4. An accepted decision is not rewritten. A new ADR replaces it, and both say so in their status.
