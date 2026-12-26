# H8a - The tables of the shop

| | |
|---|---|
| **You can then** | BOM, cut list, continuity test, markers and charts as rows, in CSV and Excel |
| **Status** | Not started |
| **Accepted** | - |
| **Needs** | [H3c](H3c.md), [H4](H4.md), [H5](H5.md) |
| **Changes** | MC-44 |
| **Read** | OU-01 OU-04 |
| **Functions** | - |

## Built in this order

- [ ] each report test-first in Engine, by the rules of ADR 0024
- [ ] names in en and vi
- [ ] CLI

## Requirements it finishes, and the test of each

| Requirement | Shown by |
|---|---|
| HR-101 | the test rows of outputs.md; every table once on the demo machine |
| HR-102 | number alone, number with harness |
| HR-104 | A30-W: wire table and cut list |
| HR-106 | `dcad-cli export tables --report cut-list --harness W3` equals the app's file |
| HR-109 | outputs.md, *Test table*: per harness and through all |
| HR-170 | outputs.md, *Harness BOM, wires* |

## The owner tries

1. Export the cut list of W2 to Excel; count three wires against the drawing.
2. Order list: is every line one you could order by?

## What happened

-
