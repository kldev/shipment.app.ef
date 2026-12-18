# 004. Dispatch

Status: done (2026-10-29). The criteria were written down from `PRODUCT.md` and the tests on 2026-12-18, when the
specs moved into the repository.

## Goal

A packed order becomes a shipment, and the admin gives it to a courier who can take it. From then on the shipment goes
step by step to the customer's door.

## Scope

- The runner turns `order-picked` into a shipment with the smallest vehicle that carries it.
- Proposals: couriers who are available, cleared and on a big enough vehicle, the nearest to the pickup point first.
- Assign, unassign before pickup, the steps to delivered, and a failure at the door.
- The ID check at handover for an 18+ order.

Out of scope: automatic assignment; several orders per courier.

## Acceptance criteria

- [x] One order gets one shipment, also when `order-picked` is delivered twice at once - `./verify dispatch`
      (`DispatchTests`, `DispatchGapTests`)
- [x] Only an available, cleared courier on a big enough vehicle is proposed or accepted - `./verify dispatch`
      (`DispatchTests`, `DispatchGapTests`)
- [x] Two assignments of one courier at once: one wins - `./verify dispatch` (`DispatchGapTests`)
- [x] Steps go in order, one at a time; an 18+ order is delivered only with the ID check - `./verify dispatch`
      (`DispatchTests`)
- [x] Unassigning works only before pickup and frees the courier - `./verify dispatch` (`DispatchTests`,
      `DispatchGapTests`)
- [x] The order follows its shipment to delivered or failed - `./verify dispatch` (`DispatchTests`)

## Surface

Slices in `Dispatch/` and `Ordering/CompleteOrder.cs`; pages Shipments, shipment detail; events `courier-assigned`,
`shipment-status-changed`, `shipment-delivered`.

Screens: [proposals](../screens/11-assign-courier-proposals.jpg),
[ID check refused](../screens/12-shipment-id-check-refused.jpg), [delivered](../screens/13-shipment-delivered.jpg).
