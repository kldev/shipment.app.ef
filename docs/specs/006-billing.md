# 006. Billing and tips

Status: done (2026-10-29). The criteria were written down from `PRODUCT.md` and the tests on 2026-12-18, when the
specs moved into the repository.

## Goal

Every order settles itself: what the customer pays and gets back, what the partner owes in commission and what the
courier earns. The payment is simulated.

## Scope

- An append-only ledger that the runner books from the events.
- At placing: the authorization. At picking: the capture of the packed goods, the fee and the tip, and a refund per
  missing line.
- A cancelled or failed order: a full refund.
- At delivery: the partner's commission on the packed goods and the courier's payout (a base and a rate per km, by
  vehicle).
- A tip of 0, 5 or 10 % of the goods, all of it for the courier.
- The Billing page by period, partner, courier and day; a card on the order and the shipment.

Out of scope: a payment provider, invoices.

## Acceptance criteria

- [x] A partial pick captures the packed goods and the fee and refunds exactly the missing quantity -
      `./verify billing` (`BillingTests`, `BillingGapTests`)
- [x] A cancelled or failed order is refunded in full, once, tip included - `./verify billing` (`BillingTests`,
      `BillingGapTests`)
- [x] The commission is taken on the goods only, the payout goes by vehicle and distance, and both round half away
      from zero - `./verify billing` (`BillingTests`, `BillingGapTests`)
- [x] The whole tip goes to the courier - `./verify billing` (`BillingTests`)
- [x] An event delivered twice, or two at once, books once - `./verify billing` (`BillingGapTests`)
- [x] No entry can be changed or deleted, the database refuses it - `./verify billing` (`BillingTests`),
      `./verify schema` (`SchemaTests`)

## Surface

Slices in `Billing/`; the runner's `BillingHandler`; table `billing.entries`; page Billing.

Screens: [billing](../screens/18-billing.jpg), [order card](../screens/19-order-billing-card.jpg),
[tip](../screens/21-new-order-tip.jpg), [tips in billing](../screens/22-billing-tips.jpg).
