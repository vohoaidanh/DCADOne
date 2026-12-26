# H1b - Inline connector: put in, take out

| | |
|---|---|
| **You can then** | A wire is split by a connector and joined again, in one step |
| **Status** | Not started |
| **Accepted** | - |
| **Needs** | [H1a](H1a.md), [H0c](H0c.md), [H8a](H8a.md) |
| **Changes** | MC-21, MC-54 (inline mark), MC-56 (inline mark symbol) |
| **Read** | AS-07 AS-08 SS-03 |
| **Functions** | - |
| **No screen of the Studio** | on the pages of the schematic |

## Built in this order

- [ ] `InsertInlineConnector`, `RemoveInlineConnector`, wires and cables
- [ ] the mark on the page
- [ ] the dialog

## Requirements it finishes, and the test of each

| Requirement | Shown by |
|---|---|
| HR-20 | AS-07: six wires into X20 at once, free cavities proposed |
| HR-21 | AS-07 then AS-08: joined back, equal to the start; the same with X20 drawn on no page |
| HR-24 | SS-03: the small mark; drawn later as a full symbol |
| HR-26 | AS-08: asks only for values that differ |
| HR-82 | an inline connector made on no page: no error anywhere (the notice HARN011 is after v1) |

## The owner tries

1. Pick three wires ▸ *Insert inline connector*: X20 is made, a small mark on each wire.
2. Change the size of one side, take X20 out: it asks which size to keep.
3. Undo to the start.

## What happened

-
