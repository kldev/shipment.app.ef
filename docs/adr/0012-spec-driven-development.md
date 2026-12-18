# 0012. Spec-driven development, the specs in the repository

Status: accepted (2026-10-29), changed 2026-12-18: the specs moved from a local wiki into `docs/specs/`

## Context

The product was described in a wiki on the author's machine, and the repository mirrored part of it. The wiki cannot
be reached from the repository: not by a reader on GitHub, not by an agent on another machine. The two copies could
also drift apart.

## Decision

- The repository is the only source. `PRODUCT.md` holds the goals with "Done when", the non-goals, the decisions and
  the state.
- Each feature is a numbered file `docs/specs/NNN-slug.md` with a goal, a scope, acceptance criteria and a proof for
  each of them. The steps and the template are in `docs/specs/README.md`.
- The author approves a spec before it is implemented. The spec itself is the task; there is no second description of
  it elsewhere.
- Done = every criterion is ticked after its proof has passed (`./verify <group>`, screenshots in `docs/screens/`).

## Consequences

- A spec changes in the same commit as the code, and its history is git's.
- Specs 001-006 were written down again from `PRODUCT.md`, `docs/domain.md` and the tests; their original wording and
  the evidence collected at the time are not here.
