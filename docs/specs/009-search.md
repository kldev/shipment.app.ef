# 009. Search from the top bar

Status: draft

## Goal

An admin with a customer on the phone finds their order, shipment or address book entry from any page by typing a code, a
name or a phone number. The field has been in the top bar from the start, but it is disabled (`PRODUCT.md`, "Not yet").

## Scope

- One field in the top bar for orders, shipments, customers, couriers and partners; a result opens its page.
- Results are grouped by kind, a few of each, and the keyboard is enough to choose one.
- Each context searches its own data; the page composes the groups (ADR 0010).

Out of scope: products, full-text search, a page of all results, a history of searches.

## Acceptance criteria

- [ ] When the code of an order or a shipment is typed, then it is the first result - `./verify browser`
      (`BrowserTests`)
- [ ] When a part of a customer's name, e-mail or phone is typed, then the customer is found - `./verify browser`
      (`BrowserTests`)
- [ ] When the text changes while results are being read, then the results of the older text are never shown -
      `./verify browser` (`BrowserTests`)
- [ ] When nothing matches, then the list says so - `./verify browser` (`BrowserTests`)

## Surface

The top bar (`MainLayout`), one search slice in each of ordering, dispatch, crm and carriers, with a REST endpoint each.

## Open questions

- Is it built now, or is the disabled field removed until then?
- From how many characters does it search: two or three?
- Are finished orders and shipments found too, or only open ones?
- Couriers have no page of their own: does a courier's result open the list of couriers?
