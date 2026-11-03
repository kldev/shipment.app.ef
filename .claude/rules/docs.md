---
paths:
  - "docs/**"
  - "PRODUCT.md"
  - "README.md"
---

# Docs (ADR 0012)

- One fact has one home: goals and state in `PRODUCT.md`, behaviour in a spec, the domain in `docs/domain.md`, the
  construction in `docs/design.md`, reasons in an ADR. Elsewhere, link to it.
- Spec: the steps and statuses are in `docs/specs/README.md`. When all criteria are ticked, set `done` with the date and
  update the table there and the state in `PRODUCT.md`.
- ADR: copy `docs/adr/_template.md` to the next number and add a row to `docs/adr/README.md`. An accepted decision is not
  rewritten: a new ADR replaces it, and the old one's status says so.
- Names, paths and commands in the docs must exist in the repository.
