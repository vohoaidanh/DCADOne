# Area: routing

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H90). Rules: [derived-data.md](../2-design/derived-data.md) §7…§11.

## Purpose

Every wire's path over its harness's topology, its cut length, the bundle per segment, and the production data of a wire;
for a harness with no topology, a length per wire that may be empty.

## Requirements met

HR-43 (with [cables.md](cables.md)), HR-63…HR-67, HR-177.

## How EPLAN and Capital do it, and what dcad chooses

| | Capital | EPLAN Harness proD | dcad |
|---|---|---|---|
| Paths | Auto-routed over bundles, with forced routes | Routed in 3D | Shortest by length; a harness is a tree, there is one way |
| Cut length | Bundle lengths + end allowances (terminal, splice), rounding | From 3D + additions | Segments + inside length + allowances + service loop, rounded up to a step |
| Bundle diameter | Computed with a fill factor | From 3D | `k · √Σd²` with a project factor |

## Behaviour

*In the Harness Studio:* paths and cut lengths are always there; the *Lengths* table and *Measure* fill the bundles; a click on a wire in the
list shows its way; the mm inside a cabinet are typed at the gland (CB-05).

**RT-01 Paths.** Computed at once for every wire with both ends on nodes of its harness: the shortest by length, the lower
segment id on a tie (never changes between runs). Nothing to press.

**RT-02 Route via - after v1** (D-H90). A route stored in a project is kept and not read.

**RT-03 Cut length.** Path + what goes on inside a cabinet + allowance at each end + loop, rounded up to the project's step. The window of the wire says it: `1100 mm = 500 + 500 + 2 × 50`; each part can be typed
for one wire or for many (CN-15). *Override* types the cut length itself (`LengthOverrideMm`): marked wherever it shows. **What is not known stays with it:** `1100 ?` while a bundle on the way is the draft's,
`1100 + A30 ?` while nobody said how far inside; in *To do*, in every table, on the prints, which say what `?` means.

**RT-04 No topology.** The wire table has one *Length* column (`OwnLengthMm`), editable, empty shown as *on site*; the cut list prints the
empty ones as *measure on site* (D-H11).

**RT-05 Bundles.** Per segment: wires, cables (once, on their sheath's path), wire count, diameter
`k · √Σd²`; `d` from the wire type part, else a table by size; `k` from Settings (1.25 by default). Shown on the segment
label and in its Properties with the list of wires.

**RT-06 Production data.** The wire table also edits a wire's type, colour, size (one value with the schematic, D-H18), strip
length at each end (else the terminal's), marker text, service loop.

**RT-07 Without a path.** The issues pane and the checks list wires with no path, each with its reason: *end not placed*
(which), *topology cut between N3 and N7*.

**RT-07a Units.** Lengths are typed and shown in the project's display units (mm or inch, CR-24) and stored in mm. Wire sizes show in mm² or as AWG
by the same settings, through Core `WireSizes` (D-H76).

**RT-08 Settings ▸ Harness.** Project values: end allowance (50 mm at each end), length step (5 mm), bundle factor (1.25), default
segment length (500 mm), spare wire length and values (300 mm), the question when plugging a placed fuse (on). A settings
page of the module (`ISettingsPage`, scope project).

## Screens

The wires list and the window of a wire, the way of a wire on the drawing, *Tables ▸ Wires*, Settings ▸ Harness.

## Data and commands

| Command | Core | Change |
|---|---|---|
| (cell edits) | `UpdateWire` (exists) with `EndA` / `EndB`, `ServiceLoopMm`, `OwnLengthMm`; the entry's `InsideLengthMm` | MC-05, MC-02 |

Engine: `HarnessRoutes` (MC-41).

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| RT-01 | two paths of 1 200 and 1 150 mm | (computed) | the 1 150 mm path |
| RT-01 | two paths of equal length | (computed twice) | the same path both times |
| RT-03 | wire 4 into A30, path 1 000, allowances 50 + 50, nothing said inside | (computed) | 1 100, open: A30; 450 at the wall: 1 550, not open |
| RT-03 | wire 5 in A30 with its own length 450; then A30-W gets a drawing | (computed) | 450 before; after it the computed one, 450 kept and not read |
| RT-03 | path 2 340, allowances 50 + 50, loop 100, step 5 | (computed) | 2 540 |
| RT-03 | path 2 343, allowances 50 + 50, step 5 | (computed) | 2 445 (rounded up) |
| RT-04 | A30-W, two wires, one length empty | print the cut list | one row *measure on site* |
| RT-05 | 14 wires of 0.35…2.5 mm² FLRY-B, k 1.25 | (computed) | the diameter of the formula, shown on the segment |

## Open questions

None.
