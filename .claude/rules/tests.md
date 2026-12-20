---
paths:
  - "tests/**"
  - "verify"
---

# Tests

- xUnit v3 on Microsoft.Testing.Platform. PostgreSQL 18 comes from Testcontainers, with the schema from the real
  migrations. No in-memory database and no mocked `DbContext`.
- Each operation is tested for success, every validation, 404 and 409 (stale row version).
- A test class has `[Trait("verify", "<group>")]`; a new group is also added to `verify`. A group without tests fails.
- What only a browser shows (dialogs, focus, navigation, a lost database) is a test in `BrowserTests`: Playwright with the
  installed Chrome, the real host on Kestrel.
- Event handlers are also tested for the same event delivered twice.
