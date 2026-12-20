# 001. Partners, customers and the catalog

Status: done (2026-10-29). The criteria were written down from `PRODUCT.md` and the tests on 2026-12-18.

## Goal

The operator keeps the stores and restaurants it works with, their pickup points and what they sell, and the customers
with their delivery addresses. Everything that has a place is on the map.

## Scope

- Partners with a kind, a commission and a status; pickup points with an address, a place on the map and opening
  hours.
- Customers with a unique e-mail and delivery addresses, exactly one of them the default.
- Products with a price, weight, size class, 18+ flag and "listed as available".
- The map (Leaflet and OpenStreetMap): the city on the dashboard, partner and customer pages, a picker in the forms.

Out of scope: stock levels. The catalog says what is listed; what is missing comes out at picking (spec 003).

## Acceptance criteria

- [x] A partner, pickup point, customer, address or product sent twice with the same id is created once - `./verify crm`
      (`PartnerTests`, `PickupPointTests`, `CustomerTests`, `CustomerAddressTests`), `./verify catalog` (`ProductTests`)
- [x] An edit with a stale row version is a 409, also when two edits arrive at once - `./verify crm` (`PartnerTests`,
      `PickupPointTests`, `CustomerTests`, `CustomerAddressTests`)
- [x] Codes and e-mails stay unique regardless of case - `./verify crm` (`PartnerTests`, `CustomerTests`)
- [x] A customer with addresses has exactly one default, also when two are added at once - `./verify crm`
      (`CustomerAddressTests`)
- [x] A SKU is unique within its partner, and hiding a product takes it off the listing - `./verify catalog`
      (`ProductTests`)
- [x] Every broken rule is refused with its own message - `./verify crm` (`PartnerTests`, `PickupPointTests`,
      `CustomerTests`, `CustomerAddressTests`), `./verify catalog` (`ProductTests`)

## Surface

Slices in `Crm/` and `Catalog/`; pages Dashboard, Partners, Customers.

Screens: [dashboard](../screens/01-dashboard.jpg), [partners](../screens/02-partners.jpg),
[partner](../screens/03-partner-detail-pickup-points-and-catalog.jpg), [customers](../screens/04-customers.jpg),
[addresses](../screens/05-customer-addresses-dark.jpg).
