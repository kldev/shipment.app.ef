# 009. Search from the top bar

Status: done (2026-12-20). The author left the open questions to the implementation on 2026-12-20; the answers are
under "Decisions".

## Goal

An admin with a customer on the phone finds their order, shipment or address from any page by typing a code, a name, an
e-mail or a phone number.

## Scope

- One field in the top bar, also on a phone, for orders, shipments, customers, couriers and partners; a result opens its
  page.
- Results are grouped by kind, at most five of each, and the keyboard is enough: Ctrl+K goes to the field, the arrows
  choose, Enter opens, Esc closes.
- Each context searches its own data and fails alone; the page composes the groups (ADR 0010).

Out of scope: products, words in another order than typed, a page of all results, a history of searches.

## Decisions

- It searches from two characters, 250 ms after the last one. Enter before the results are there opens the first one.
- A page that opens puts the focus on its heading, but never takes it from somebody who is already at work on that page:
  leaving the field closes the search.
- Any part of a text matches, without regard to case and diacritics ("krol" finds "Król": the PostgreSQL extension
  `unaccent`); a phone number matches without regard to its spaces and dashes.
- Orders and shipments are found by their customer too, because a caller rarely knows a code. Ended ones are found with
  their status; the newest are first.
- A courier has no page of their own: the result opens Couriers with this one courier.
- There is no index for it: the tables are read whole, which is fine for one city's operator. When it gets slow, the
  next step is a trigram index (`pg_trgm`).

## Acceptance criteria

- [x] When the code of an order or a shipment is typed, then it is the first result, and Enter opens it, also from the
      page of another order - `./verify browser` (`SearchBarTests`), `./verify search` (`SearchTests`)
- [x] When a part of a customer's name, e-mail or phone is typed, then the customer, their orders and their shipments
      are found, also without diacritics - `./verify search` (`SearchTests`)
- [x] When a courier's name, phone or plate, or a partner's name or code is typed, then they are found -
      `./verify search` (`SearchTests`)
- [x] When the text changes while results are being read, then the results of the older text are never shown -
      `./verify browser` (`SearchBarTests`)
- [x] When somebody types the moment the page appears, then it is searched and the field keeps the focus -
      `./verify browser` (`SearchBarTests`)
- [x] When a courier is opened with the keyboard, then the focus moves from the field to the heading of Couriers -
      `./verify browser` (`SearchBarTests`)
- [x] When nothing matches, then the list says so - `./verify browser` (`SearchBarTests`)
- [x] When one context cannot be read, then the others still answer - `./verify browser` (`SearchBarTests`)
- [x] When the text is shorter than two characters or only a wildcard (`%`, `_`), then nothing is found -
      `./verify search` (`SearchTests`)

## Surface

`Components/Layout/GlobalSearch.razor` in the top bar; the slices `SearchOrders`, `SearchShipments`, `SearchCustomers`,
`SearchPartners` and `SearchCouriers` with `GET /api/v1/<list>/search?text=`; the migration `Unaccent`.

Screen: [search](../screens/24-search.jpg).
