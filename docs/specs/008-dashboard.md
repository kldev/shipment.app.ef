# 008. Dashboard of what waits

Status: done (2026-12-20). The author left the open questions to the implementation on 2026-12-20; the answers are
under "Decisions".

## Goal

An admin who signs in sees at once what needs a person now, and gets there with one click. Before this, the dashboard
repeated the menu, so nobody learned anything from it.

## Scope

- Four cards in the order of an order's way: orders to pack, shipments without a courier, shipments running late,
  couriers who are not cleared or have a document about to expire.
- Each card has its number, the five most urgent rows with a link to each, and a link to the whole list.
- A card that cannot be read fails alone, like a card of a detail page (ADR 0010).

Out of scope: charts, history, sums of money (Billing has them), settings per user.

## Decisions

- A wait is shown in red from the same limits as on the lists: 15 minutes for packing, 10 for a courier. A late shipment
  and a courier who is not cleared are always red.
- The page refreshes itself every 10 seconds, all cards together.
- The map of the city, the copy of the menu and the list of lifecycle events are gone: Couriers and Live tracking have
  the maps where something is done with them.
- A card with nothing to do says so in words instead of showing a zero.

## Acceptance criteria

- [x] When an order is placed, then the number of orders to pack grows by one without a reload, and the card's link
      opens Picking - `./verify browser` (`DashboardTests`)
- [x] When a shipment has no courier, then it is counted as waiting until one is assigned - `./verify browser`
      (`DashboardTests`)
- [x] When a shipment will arrive after the promised time, then it is listed as late - `./verify browser`
      (`DashboardTests`)
- [x] When nothing waits, then the card says so instead of showing zero - `./verify browser` (`DashboardTests`)
- [x] When one context cannot be read, then only its card says so - `./verify browser` (`DashboardTests`)

## Surface

The page Dashboard, on the slices `ListPickingQueue`, `ListShipments`, `ListTracking` and `ListClearance`; the limits are
in `Presentation/Waiting.cs`. No new table, endpoint or event.

Screen: [dashboard](../screens/01-dashboard.jpg).
