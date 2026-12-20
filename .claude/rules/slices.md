---
paths:
  - "libs/Shipment.Application/**"
  - "libs/Shipment.Domain/**"
  - "libs/Shipment.Messaging.Contracts/**"
  - "apps/Shipment.Runner/**"
---

# Slices, domain and events (ADR 0007, 0008, 0013, 0014, 0015)

## A new operation

1. Put the rule in the entity in `libs/Shipment.Domain/<Context>/`; it refuses with `Result`/`Error`.
2. Add `libs/Shipment.Application/<Context>/<VerbNoun>.cs`: a static class with its `Command`, `Request` or `Filter`,
   `Map`, endpoint and `Handler : IHandler`. Handlers are registered automatically. Example: `Crm/UpdatePartner.cs`.
3. Put the route in `Http/ApiRoutes.cs` and call the slice's `Map` in `<Context>Endpoints`.
4. Add the tests (`.claude/rules/tests.md`).

## Commands

- Load, `db.Expect(entity, rowVersion)`, let the domain decide, then one `db.SaveAsync(...)`, which turns races into 409.
- An integration event is `db.Enqueue(message, now)` before that same save. Register a new message type in
  `OutboxMessageTypes`; its handler in the runner calls a slice and must be idempotent.
- A row of a lower context changes in the same save only when the person must have the answer at once, and only through
  its entity's method (ADR 0015): `courier.TakeForShipment()`. Otherwise an event.
- Refusals: `Error.Validation` 400, `Error.NotFound` 404, `Error.Conflict` or `Error.Stale` 409. The message is an
  English sentence shown to people as it is.
- Creates take the id from the caller (ADR 0009): same id and content is a no-op, same id with other content is a 409.

## Queries

- One chain from `db.<Set>` to the `Async` call: filters, order, `Take`, projection last. Example:
  `Ordering/ListPickingQueue.cs`.
- `WhereIf(given, predicate)` for an optional filter; a named `IQueryable` extension (`WaitingForStore()`) when a
  condition has a meaning or repeats.
- Return `*Row` records. Project with `ToRows(...)`, or `ToRowsAsync(...)` when part of a row is computed in C#. A
  projection used once stays in its slice.
- `AsNoTracking()` for entities that are read and not changed.

## Not here

- No repository, no mediator, and no slice that calls another slice's handler.
- `Shared/` holds only what at least two slices of the context use.
