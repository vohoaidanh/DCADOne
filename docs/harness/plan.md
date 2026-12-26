# Harness - plan

The order of the work and the rules of a step ([README](README.md)). Each step has one sheet in `steps/`: what you can do after it, the changes it
makes, the requirements it finishes with the test of each, the order it is built in and what the owner tries. Where we are: [STATUS.md](STATUS.md).
Status: approved at G4, 2026-12-25 (D-H78); cut into smaller steps 2026-12-26 (D-H86), waits for the owner's word.

## How a step goes

1. **Start.** Its *Needs* are accepted, or built and only waiting for the owner. Read the sheet, the items under *Read*, nothing more. `check-docs.mjs` is clean.
   Set the sheet to *Building*.
2. **Tests first.** Each requirement on the sheet gets its test with the case written there, carrying its id: `[Trait("Harness", "HR-60")]`. A function
   of the register gets one with its `F-` id.
3. **Build** in the order of the sheet: Core and Engine before any screen. Tick each task; one commit a task, the app builds after each. A model change
   lands with its file mapping and schema (MC-55); golden files only through `DCAD_UPDATE_GOLDEN=1`.
4. **The agent's run.** Related tests at each task; at the end the full suite, zero warnings, `dotnet format`, architecture tests, timing tests alone. The
   agent does what is under *The owner tries* in the app itself, en and vi, pictures in `docs/ui/shots/H<step>/`. What was found goes under
   *What happened*. Set the sheet to *Built*, `check-docs.mjs --write`.
5. **The owner tries** the list on the sheet: five to ten minutes. The words and the date go to *Accepted*. What is not right is mended in the same
   step; what is new becomes a decision and, when it is work, a task or a step of its own.
6. **The next step** starts after that. At most one step waits for the owner at a time; P6 may run beside the others.

A step never grows while it is built. When it does, it is cut: the rest gets a sheet of its own.

## Before the harness

| Step | What | Needs |
|---|---|---|
| **[P1](steps/P1.md)** | A device with no part says what wires land on | - |
| **[P2](steps/P2.md)** | Cabinets on the schematic | P1 |
| **[P3](steps/P3.md)** | The owner signs the Schematic (S9) | P2 |
| **[P4](steps/P4.md)** | One canvas for both workspaces | P3 |
| **[P5](steps/P5.md)** | The Properties window can stay open | P4 |
| **[P6](steps/P6.md)** | Connector families in the library | P1 |

## The harness

| Step | What | Needs |
|---|---|---|
| **[H0a](steps/H0a.md)** | A harness and its topology in the file | P4 |
| **[H0b](steps/H0b.md)** | Ends, wires, cables and the sheet in the file | H0a |
| **[H0c](steps/H0c.md)** | The rules that always hold | H0b |
| **[H1a](steps/H1a.md)** | One number for a wire through connectors | H0b |
| **[H1b](steps/H1b.md)** | Inline connector: put in, take out | H1a, H0c |
| **[H2a](steps/H2a.md)** | The harnesses are found | H1b, P5 |
| **[H2b](steps/H2b.md)** | See the drawing | H2a |
| **[H2c](steps/H2c.md)** | Work on the drawing | H2b |
| **[H2d](steps/H2d.md)** | What belongs to which harness | H2c |
| **[H2e](steps/H2e.md)** | Cabinets and glands | H2d, P2 |
| **[H3a](steps/H3a.md)** | Connectors: housing, terminals, seals | H2d, P6 |
| **[H3b](steps/H3b.md)** | Rings, splices, branches | H3a |
| **[H3c](steps/H3c.md)** | Fuse boxes and spare wires | H3b |
| **[H4](steps/H4.md)** | Cables | H3a, H2e |
| **[H5](steps/H5.md)** | Protection and what is on the bundles | H3a |
| **[H8a](steps/H8a.md)** | The tables of the shop | H3c, H4, H5 |
| **[H8b](steps/H8b.md)** | The sheet and the prints | H8a |
| **[H8c](steps/H8c.md)** | Marked wires and the overview | H8b |
| **[H9a](steps/H9a.md)** | Add-ons can read and add | H8c |
| **[H9b](steps/H9b.md)** | The whole, measured and signed | H9a |

H6 and H7 left v1 (D-H70, D-H66); the numbers are not used again.

## Why in this order

- **H0** first and in three: the file, then what hangs on it, then the rules. Nothing is seen, so the owner's check is one question: do old projects open
  and save unchanged?
- **H1** before the Studio: it offers an inline connector as the fix for a wire between two harnesses, and one number for both sides must hold first.
- **H2** in five: the harnesses are found and right before one is drawn (H2a), drawn before it can be changed (H2b); then work on it (H2c), who it belongs
  to (H2d), cabinets (H2e).
- **H3** after that: a chart is about a connector of a harness on its drawing. Slots come last of the three; until then `HarnessEnds.RealEnd` answers with
  the pin as drawn (MC-08a), so nothing written before has to change.
- **H4** and **H5** need the terminals and the bundles; a cable counts in the bundle that protections are sized from.
- **H8** prints what is there: rows first (H8a), the sheet (H8b), marked wires and the overview (H8c).
- **H9** measures and signs the whole.

What is missing on a harness (`HarnessNeeds`) grows with the steps: lengths and paths in H2c, wires between harnesses in H2d, ends in H3, all of it by H5 (HR-91).

## Not in this plan

The requirements under *Not in version 1* in [requirements.md](1-overview/requirements.md), with MC-13 and MC-50.
