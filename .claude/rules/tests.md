---
paths:
  - "tests/**"
  - "verify"
---

# Tests

- xUnit v3 on Microsoft.Testing.Platform. PostgreSQL 18 comes from Testcontainers, with the schema from the real
  migrations. No in-memory database and no mocked `DbContext`.
- Each operation is tested for success, every validation, 404 and 409 (stale row version).
- A folder per context, a class per operation or screen: `Ordering/PickingTests`. The class has
  `[Trait("verify", "<group>")]`; a new group is also added to `verify`. A group without tests fails.
- A test reads as a sentence and shows one rule. `Scenarios/` leads to a state (`TestShop.OpenAsync`, `order.PackAsync`,
  `TestCourier.ReadyAsync`), the test does the step in question and checks it. Numbers that matter stay in the test.
- `TestOrder` and `TestShipment` remember the row version; pass one by hand only to show a conflict.
- A valid body comes from `Valid`, a refusal is `Valid.X() with { ... }`. Several refusals of one operation are a
  `[Theory]` over named `Cases`.
- Read and send the slices' own records. The names on the wire are held by `Web/api-contract.v1.json`: after a meant
  change of the API run `ApiContractTests` once with `UPDATE_API_CONTRACT=1` and commit the file.
- The database is shared: a test makes its own data, changes no demo row, and puts back what it must change (`Cleanup`).
- No fixed waiting: wait for the state (`Expect`, `WaitForBlockedReadAsync`).
- What only a browser shows (dialogs, focus, navigation, a lost database) is a `BrowserTest` in `Browser/`: Playwright
  with the installed Chrome, the real host on Kestrel.
- Event handlers are also tested for the same event delivered twice.
- `Shipment.Tests` calls a reaction's slice itself. What the runner adds - relay, broker, Wolverine, OSRM - is tested in
  `Shipment.Runner.Tests` (group `runner`): a test does what people do and waits for the events (`Trip`, `EventuallyAsync`).
- A new module goes into the order in `Architecture/BoundaryTests`.
