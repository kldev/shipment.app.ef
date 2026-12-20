# 008. Dashboard of what waits

Status: draft

## Goal

An admin who signs in sees at once what needs a person now, and gets there with one click. Today the dashboard repeats
the menu with descriptions and the names of the contexts, so nobody learns anything from it.

## Scope

- Numbers of what waits, each a link to its list: orders to pack, shipments without a courier, shipments running late,
  couriers who are not cleared or have a document about to expire.
- The map of the city stays; the cards that repeat the menu and the list of lifecycle events go.
- A number that cannot be read fails alone, like a card of a detail page (ADR 0010).

Out of scope: charts, history, sums of money (Billing has them), settings per user.

## Acceptance criteria

- [ ] When an order is placed, then the number of orders to pack grows by one, and its link opens Picking -
      `./verify browser` (`BrowserTests`)
- [ ] When a shipment has no courier, then it is counted as waiting until one is assigned - `./verify browser`
      (`BrowserTests`)
- [ ] When nothing waits, then the dashboard says so instead of showing zeros - `./verify browser` (`BrowserTests`)
- [ ] When one context cannot be read, then only its number says so - `./verify browser` (`BrowserTests`)

## Surface

The page Dashboard. The existing slices `ListPickingQueue`, `ListShipments`, `ListTracking` and `ListClearance` have the
data; no new table and no event.

## Open questions

- Are these four numbers the right ones, and in this order?
- When is an order or a shipment "too long" and shown in red: after 15 minutes of waiting for packing and 10 for a
  courier, as the lists do now?
- Does the dashboard refresh by itself, like Live tracking, or only when it is opened?
- Does the map stay, or does it move to Live tracking?
