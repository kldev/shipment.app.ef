# 003. Orders and picking

Status: done (2026-10-29). The criteria were written down from `PRODUCT.md` and the tests on 2026-12-18.

## Goal

An admin places an order for a customer, and the store packs it. What is not on the shelf is found out at picking, and
the customer does not pay for it.

## Scope

- An order from one partner and one open pickup point, with prices and the address copied at that moment.
- The delivery fee by straight-line distance, in bands; a six-step "New order" wizard.
- Picking on a tablet-sized screen: every line is packed or missing, also in part; a missing product can be taken off
  the catalog at once.
- The order page with its timeline; the picking queue and history.

Out of scope: a storefront for customers; one order from several partners.

## Acceptance criteria

- [x] An order copies prices and the address, and its fee is that of its distance; the same id places it once -
      `./verify ordering` (`PlaceOrderTests`)
- [x] The same id with other content, also only another tip, is refused - `./verify ordering` (`PlaceOrderTests`)
- [x] The wizard shows the fee of the chosen customer's address, also when the customer is changed on the way -
      `./verify browser` (`OrderWizardTests`)
- [x] A paused partner takes no orders, and every other broken rule is refused with its message - `./verify ordering`
      (`PlaceOrderTests`)
- [x] Picking needs a decision on every line, within its quantity - `./verify ordering` (`PickingTests`)
- [x] With a missing line the order charges only what was packed and says what is missing - `./verify ordering`
      (`PickingTests`)
- [x] When nothing is on the shelf the order is cancelled; a ready order can be neither cancelled nor picked again -
      `./verify ordering` (`PickingTests`, `CancelOrderTests`)
- [x] The history shows who packed and what was missing - `./verify ordering` (`PickingHistoryTests`)

## Surface

Slices in `Ordering/`; pages Orders, New order, Picking, Picking history; events `order-placed`, `order-picked`,
`order-cancelled`.

Screens: [new order](../screens/08-new-order-summary.jpg), [picking](../screens/09-picking-with-missing-lines.jpg),
[order](../screens/10-order-detail-after-picking.jpg).
