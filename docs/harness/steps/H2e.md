# H2e - Cabinets and glands

| | |
|---|---|
| **You can then** | The wiring inside a box is a harness of its own; wires go in by glands or a wall connector |
| **Status** | Not started |
| **Accepted** | - |
| **Needs** | [H2g](H2g.md), [P2](P2.md) |
| **Changes** | MC-29b, MC-56 (bulkhead parts) |
| **Read** | CB-03 CB-04 CB-05 CB-06 CB-12 RT-04 |
| **Functions** | F-13 |

## Built in this order

- [ ] entry nodes and the wires through them
- [ ] the gland tool and window
- [ ] the wire list of a harness with no drawing

## Requirements it finishes, and the test of each

| Requirement | Shown by |
|---|---|
| HR-03 | CB-03 |
| HR-23 | CB-04 |
| HR-36 | CB-05, all three |
| HR-65 | A30-W with an empty length: *on site*, no error |

## The owner tries

1. Put two glands in the wall of A30, tick a wire over to the second.
2. Type 450 mm inside: the cut length grows by 450.
3. Take the glands off: the wires still go into A30.

## What happened

-
