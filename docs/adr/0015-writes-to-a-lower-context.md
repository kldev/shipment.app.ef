# 0015. A slice may change a lower context's row in its own transaction

Status: accepted (2026-12-20). Replaces "a slice writes only its own tables" of ADR 0008; the rest of ADR 0008 stays.

## Context

ADR 0008 says that a slice writes only its own tables. Two rules of the product do not fit it, and the code has never
followed it there:

- `AssignCourier` takes the courier (`carriers`) together with the shipment (`dispatch`). `UnassignCourier`,
  `AdvanceShipment` and `FailShipment` let the courier go.
- `FinishPicking` (`ordering`) takes a missing product off the catalog (`catalog`) when the store says so.

A courier must never have two shipments. With an event in between, two admins could both be told "assigned", and one of
them would have to be told later that it was not true.

## Decision

- A slice may change a row of a **lower** context in the same `SaveChanges` when the person must have the answer at once.
- It does so only through a method of that context's entity (`Courier.TakeForShipment`, `Courier.Release`,
  `Product.SetListed`), so the rule stays with its owner.
- Everything else across contexts stays an integration event (ADR 0007). A higher context is never written or read.

## Consequences

- One transaction decides: the row version of the courier refuses the second of two assignments at once.
- `carriers` and `catalog` can not become services of their own without changing these slices.
- `Architecture/BoundaryTests` holds the direction (nothing knows a higher context). That a write goes through the
  entity's method is held by the entities' private setters.

## Considered

- An event to `carriers` and a reservation with a timeout: rejected - a page that waits for an answer, and a
  compensation, for a rule one transaction holds.
- Moving the shift status into `dispatch`: rejected - the shift belongs to the courier, also without a shipment.

## Revisit when

`carriers` or `catalog` leaves the process or the database.
