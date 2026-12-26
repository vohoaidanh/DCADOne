# H1a - One number for a wire through connectors

| | |
|---|---|
| **You can then** | A wire keeps its number on both sides of an inline connector drawn on the schematic |
| **Status** | Not started |
| **Accepted** | - |
| **Needs** | [H0b](H0b.md) |
| **Changes** | MC-06, MC-24 |
| **Read** | AS-09 |
| **Functions** | - |
| **No screen of the Studio** | on the pages of the schematic |

## Built in this order

- [ ] `WireRuns`
- [ ] the number rule of the validator
- [ ] renumber, lock, paste, reconnect by run

## Requirements it finishes, and the test of each

| Requirement | Shown by |
|---|---|
| HR-22 | AS-09; three pieces through X10 and X20 share 1023; renumber, lock and find act on all three; another wire may not take 1023 |

## The owner tries

1. Draw a wire on each side of an inline connector: both take one number.
2. Change the number on one side: the other follows.
3. *Renumber*: they stay together.

## What happened

-
