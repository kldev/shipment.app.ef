# 002. Couriers and compliance

Status: done (2026-10-29). The criteria were written down from `PRODUCT.md` and the tests on 2026-12-18, when the
specs moved into the repository.

## Goal

The operator knows who can ride now, on what, and whether they are allowed to. A courier without valid documents may
be on a shift, but gets no shipment.

## Scope

- Couriers on a bike, in a car or in a van; each vehicle type has its limits of size and weight.
- Shifts (`offline`, `available`, `busy`) and the last position, moved on the map.
- Documents with a number, an expiry date and a verification; clearance with its reasons.
- The age check: which products of an order are 18+.

Out of scope: accounts for couriers; the admin acts for them (ADR 0006).

## Acceptance criteria

- [x] A car or a van needs a plate, a bike has none - `./verify carriers` (`CarriersTests`, `CarriersGapTests`)
- [x] A busy courier can neither end the shift nor change the vehicle - `./verify carriers` (`CarriersTests`,
      `CarriersGapTests`)
- [x] A bike courier is cleared with a verified ID; a car or van courier also needs a driving licence and vehicle
      insurance - `./verify compliance` (`ComplianceTests`), `./verify domain` (`DomainTests`)
- [x] A document valid until today still counts; an expired one blocks and the reason says which -
      `./verify compliance` (`ComplianceGapTests`)
- [x] A courier who is not cleared may start a shift but cannot be assigned - `./verify compliance`
      (`ComplianceGapTests`)
- [x] The age check names the restricted products - `./verify compliance` (`ComplianceTests`)

## Surface

Slices in `Carriers/` and `Compliance/`; pages Couriers, Compliance.

Screens: [couriers](../screens/06-couriers-and-map.jpg), [compliance](../screens/07-compliance.jpg).
