# H2c - Shape the drawing

| | |
|---|---|
| **You can then** | Branches are moved, turned, bent, tidied; what a harness shows is set; each thing is deleted on its own |
| **Status** | Not started |
| **Accepted** | - |
| **Needs** | [H2b](H2b.md) |
| **Changes** | MC-29 (edits), MC-52a (tool) |
| **Read** | TP-03 TP-04 TP-06 TP-06a TP-07 TP-10 HD-08 |
| **Functions** | F-02 F-03 F-04 F-05 F-06 F-07 F-08 F-09 F-10 F-11 F-44 F-45 F-52 |

## Built in this order

- [ ] commands on the topology, test-first, `SegmentEdits` under all of them
- [ ] select, drag, turn, bend, tidy
- [ ] settings and delete rules

## Requirements it finishes, and the test of each

| Requirement | Shown by |
|---|---|
| HR-60 | TP-03, TP-04 |
| HR-140 | tidy: same lengths, same cut lengths, right angles |
| HR-150 | a branch dragged longer: typed lengths unchanged, one step |
| HR-157 | a splice slid 100 mm: the two bundles add up as before |
| HR-163 | W2 without lengths, W1 with; saved; printed as shown; the same for every harness |
| HR-173 | TP-06, all three; each kind of thing deleted, what else changed is nothing |

## The owner tries

1. Pull a branch longer, turn it, bend it, *Tidy*: the lengths in mm stay.
2. Delete a point between two bundles: one bundle, the sum of both.
3. Delete a connector: its bundle stays. Put it back.
4. Hide the lengths of W2: W1 still shows them.

## What happened

-
