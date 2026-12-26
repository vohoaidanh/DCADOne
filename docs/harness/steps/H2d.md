# H2d - What belongs to which harness

| | |
|---|---|
| **You can then** | Parts are put on, moved to another harness; a harness is cut, merged; the schematic shows the harnesses in colour |
| **Status** | Not started |
| **Accepted** | - |
| **Needs** | [H2c](H2c.md) |
| **Changes** | MC-22, MC-23, MC-31, MC-54 (colour by harness) |
| **Read** | AS-02 AS-03 AS-04 AS-05 AS-06 AS-10 AS-11 TP-05 SS-01 SS-02 SS-09 |
| **Functions** | F-12 F-21 F-22 F-23 F-24 F-32 F-33 |

## Built in this order

- [ ] commands: assign, split, merge, cut
- [ ] the tool with its preview
- [ ] the Assignment table
- [ ] *Colour by harness*

## Requirements it finishes, and the test of each

| Requirement | Shown by |
|---|---|
| HR-04 | AS-03 |
| HR-05 | AS-10; W3 and W4 merged: one piece where they shared a stud |
| HR-10 | AS-04 |
| HR-11 | SS-02 |
| HR-12 | the cases of derived-data §3, one test each |
| HR-13 | a wire by hand stays when its connector moves |
| HR-15 | a wire between W1 and W2 listed with its two fixes |
| HR-16 | SS-01 |
| HR-131 | TP-05 |
| HR-132 | *Add all* puts on what is wired, no more; a part with no wire is said |
| HR-137 | an inline connector on the trunk: two harnesses, wires cut in runs, one step |
| HR-138 | a wire added on the schematic: W2 marked, its effect named |
| HR-148 | a connector dragged to W3's row is in W3 |
| HR-153 | cut at 320 mm: 320 and the rest; sides swapped; the box side keeps the tag |

## The owner tries

1. Drag a connector to another harness.
2. Cut W2 at 320 mm: the far side is a new harness, the wires keep their numbers.
3. Merge them again.
4. On the schematic turn *Colour by harness* on.

## What happened

-
