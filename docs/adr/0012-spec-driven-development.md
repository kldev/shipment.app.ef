# 0012. Spec-driven development, the specs in the repository

Status: accepted (2026-10-29), changed 2026-12-18: the specs are in `docs/specs/`

## Context

A reader on GitHub and an agent on any machine must be able to understand and change the product from the repository
alone. A description kept in two places drifts apart.

## Decision

- The repository is the only source. `PRODUCT.md` holds the goals with "Done when", the non-goals and the
  state; the decisions are in `docs/adr/`.
- Each feature is a numbered file `docs/specs/NNN-slug.md` with a goal, a scope, acceptance criteria and a proof for
  each of them. The steps and the template are in `docs/specs/README.md`.
- The author approves a spec before it is implemented. The spec itself is the task; there is no second description of
  it elsewhere.
- Done = every criterion is ticked after its proof has passed (`./verify <group>`, screenshots in `docs/screens/`).

## Consequences

- A spec changes in the same commit as the code, and its history is git's.
- Specs 001-006 were written down from `PRODUCT.md`, `docs/domain.md` and the tests after the features were built.
