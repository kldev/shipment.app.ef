# Specs

Shipment is built spec by spec (ADR 0012), and the specs are these files. Nothing outside the repository is needed to
understand or change the product.

| Spec | Contexts | Status | Proof |
|---|---|---|---|
| [001 Partners, customers and the catalog](001-partners-customers-catalog.md) | crm, catalog | done | `./verify crm`, `./verify catalog` |
| [002 Couriers and compliance](002-couriers-compliance.md) | carriers, compliance | done | `./verify carriers`, `./verify compliance` |
| [003 Orders and picking](003-orders-picking.md) | ordering | done | `./verify ordering` |
| [004 Dispatch](004-dispatch.md) | dispatch | done | `./verify dispatch` |
| [005 Tracking](005-tracking.md) | tracking | done | `./verify tracking` |
| [006 Billing and tips](006-billing.md) | billing | done | `./verify billing` |
| [007 E-mails to customers](007-customer-emails.md) | notifications | rejected | - |
| [008 Dashboard of what waits](008-dashboard.md) | all, on the page | done | `./verify browser` |
| [009 Search from the top bar](009-search.md) | all, on the page | done | `./verify search`, `./verify browser` |

## How the documents share the work

| Question | File |
|---|---|
| Why the product exists, what it will not do, what is next | [`PRODUCT.md`](../../PRODUCT.md) |
| What a feature must do, and how we know that it does | a spec here |
| What the words mean, how the contexts and events fit together | [`docs/domain.md`](../domain.md) |
| How it is built | [`docs/design.md`](../design.md) |
| Why it is built this way | [`docs/adr/`](../adr/README.md) |

## Working with a spec

1. Copy [`_template.md`](_template.md) to `NNN-slug.md` with the next number, and add a row to the table above.
   Status: `draft`.
2. The author reads and approves it: status `approved`. An open question is answered before that, not in the code.
3. Implement it: status `in progress`. A criterion is ticked only when its proof has been run and passed.
4. All criteria ticked: status `done` with the date. Update the table above, the state in `PRODUCT.md` and, when the
   domain changed, `docs/domain.md`.

A later change of a finished feature changes its spec in the same commit. A decision with alternatives is an ADR, and
the spec links to it. Numbers are never reused: a spec the author decides not to build stays here as `rejected`, with
the date.
