# 005. Tracking

Status: done (2026-10-29). The criteria were written down from `PRODUCT.md` and the tests on 2026-12-18.

## Goal

The admin sees where each shipment is, how far it still has to go and whether it will be on time.

## Scope

- On `courier-assigned` the runner fetches both legs from OSRM: to the pickup point and on to the customer.
- When OSRM does not answer, straight lines marked as approximate.
- The shipment page draws the legs, the path driven and the courier, with the distance left and the ETA; Live tracking
  shows every shipment on its way.
- A simulator per shipment moves the demo's courier and waits at each stop for the status button.

Out of scope: positions from a courier's phone; a tracking page for customers.

## Acceptance criteria

- [x] A route is stored once per courier, and the ETA follows the courier's position - `./verify tracking`
      (`LiveTrackingTests`)
- [x] Another courier replaces the route, and the simulator starts over - `./verify tracking` (`LiveTrackingTests`)
- [x] A simulated step moves along the line and stops at its end - `./verify tracking` (`GeoLineTests`,
      `LiveTrackingTests`)
- [x] When more shipments have ended than one list returns, then those on their way are still all shown -
      `./verify tracking` (`LiveTrackingTests`)
- [x] Pages never call OSRM, only the runner does - by design: the client is in `apps/Shipment.Runner/Tracking/`

## Surface

Slices in `Tracking/`; the runner's `OsrmClient`, `RouteFetchHandler` and `SimulatorService`; page Live tracking and
the card on the shipment.

Screens: [to the pickup point](../screens/14-tracking-to-pickup.jpg), [live](../screens/15-live-tracking.jpg),
[to the customer](../screens/16-tracking-to-customer.jpg), [delivered](../screens/17-tracking-delivered.jpg).
