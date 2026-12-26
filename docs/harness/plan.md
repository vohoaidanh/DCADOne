# Harness - plan

The order of the work and the rules of a step ([README](README.md)). Each step has one sheet in `steps/`: what you can do after it, the changes it
makes, the requirements it finishes with the test of each, the order it is built in and what the owner tries. Where we are: [STATUS.md](STATUS.md).
Status: approved at G4, 2026-12-25 (D-H78); cut into smaller steps 2026-12-26 (D-H86) and put in three milestones the same day (D-H101); waits for the owner's word.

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
6. **The next step** starts after that. At most one step waits for the owner at a time; P6 and P8 may run beside the others. A step with nothing to see (*Accepted by: its tests* on the sheet) waits for nobody.
7. **At the end of a milestone** the owner makes one harness of their own with it, up to the paper.

A step never grows while it is built. When it does, it is cut: the rest gets a sheet of its own.

## Milestone 1 - the first harness on paper

From a schematic to a drawing, a bill of materials and a cut list the shop can work from. Tried on the frame harness of the [reference machine](reference-machine.md) (A-11) and on one of the owner's own.

| Step | What | Needs |
|---|---|---|
| **[P1](steps/P1.md)** | A device with no part says what wires land on | - |
| **[P3](steps/P3.md)** | The owner signs the Schematic (S9) | P1 |
| **[P7](steps/P7.md)** | The app changes between Schematic and Harness | P3 |
| **[P4](steps/P4.md)** | One kit for both workspaces | P7 |
| **[P5](steps/P5.md)** | The Properties window can stay open | P4 |
| **[P8](steps/P8.md)** | Housings, terminals, seals and cables made in the app | P1 |
| **[P6](steps/P6.md)** | The connector families of the shop | P8 |
| **[H0a](steps/H0a.md)** | A harness and its topology in the file | - |
| **[H0b](steps/H0b.md)** | Ends, wires, cables and the sheet in the file | H0a |
| **[H0c](steps/H0c.md)** | The rules that always hold | H0b |
| **[H1a](steps/H1a.md)** | One number for a wire through connectors | H0b |
| **[H2a](steps/H2a.md)** | The harnesses are found | H1a, H0c, P5 |
| **[H2b](steps/H2b.md)** | See the drawing | H2a |
| **[H2c](steps/H2c.md)** | Shape the drawing | H2b |
| **[H2f](steps/H2f.md)** | Lengths | H2c |
| **[H3d](steps/H3d.md)** | Wires: pick, find, change many | H2f |
| **[H3a](steps/H3a.md)** | Connectors: housing, terminals, seals | H3d, P6 |
| **[H3e](steps/H3e.md)** | Ends without a housing | H3a |
| **[H8a](steps/H8a.md)** | The first papers | H3e |

H0a, H0b, H0c and P8 touch no screen of the Schematic: they may be built while P3 waits for the owner.

## Milestone 2 - the whole machine

Harnesses that meet, boxes and their wiring, fuses, cables, what is on the bundles. Tried on the demo machine and `machine-24v` (A-01, A-02, A-05, A-08 to A-10).

| Step | What | Needs |
|---|---|---|
| **[H1b](steps/H1b.md)** | Inline connector: put in, take out | H1a, H0c, H8a |
| **[H2d](steps/H2d.md)** | What belongs to which harness | H1b |
| **[H2g](steps/H2g.md)** | Cut, split and merge a harness | H2d |
| **[P2](steps/P2.md)** | Cabinets on the schematic | P3 |
| **[H2e](steps/H2e.md)** | Cabinets and glands | H2g, P2 |
| **[H3b](steps/H3b.md)** | Splices, branches, built-in components | H2g |
| **[H3c](steps/H3c.md)** | Fuse boxes and spare wires | H3b, H2e |
| **[H4](steps/H4.md)** | Cables | H2e |
| **[H5](steps/H5.md)** | Protection and what is on the bundles | H8a |

## Milestone 3 - the shop, companies and add-ons

| Step | What | Needs |
|---|---|---|
| **[H8d](steps/H8d.md)** | All tables of the shop | H3c, H4, H5 |
| **[H8b](steps/H8b.md)** | The sheet and the prints window | H8d |
| **[H8c](steps/H8c.md)** | Marked wires and the overview | H8b |
| **[H9c](steps/H9c.md)** | A company's library | H8d |
| **[H9a](steps/H9a.md)** | Add-ons from a folder | H8c |
| **[H9b](steps/H9b.md)** | The whole, measured and signed | H9a, H9c |

H6 and H7 left v1 (D-H70, D-H66); the numbers are not used again. Until 2026-12-26 the plan had 26 steps, the first cut list at the 22nd (D-H101).

## Why in this order

- **What can go wrong most comes first**: can somebody build a harness from these papers? Milestone 1 answers it, with one harness that has no box, no cable and no conduit.
- **P7** before the module: a second workspace has to have a place. **P4** before it too: what the harness pages need of the Schematic is taken out of it, not copied.
- **P8, P6** before H3a: there is something to choose.
- **H2a** finds the harnesses and is right before one is drawn (H2b); then its shape (H2c), its lengths (H2f), its wires (H3d), its ends (H3a, H3e), its papers (H8a).
- **Milestone 2** adds one kind of thing a step. Cabinets on the schematic (P2) come where the harness first needs them (H2e). Until H3c `HarnessEnds.RealEnd` answers with the pin as drawn (MC-08a).
- **Milestone 3** is what a shop that works with it every day needs: every table, prints in one go, its own values and columns, add-ons.

A screen that is not in the mockup yet (features.md, *Still to be drawn*) is drawn there and shown before its step is coded (D-H93). What is missing on a harness (`HarnessNeeds`) grows with the steps;
all of it by H5 (HR-91).

## Not in this plan

The requirements under *Not in version 1* in [requirements.md](1-overview/requirements.md), with MC-13 and MC-50.
