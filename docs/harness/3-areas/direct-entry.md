# Area: direct entry

> **Not in v1 (D-H70, 2026-12-25).** The owner: starting from the schematic and generating the harness is easier and quicker. Kept as the
> start for an add-on; nothing here is built or reviewed for G3.

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23 written ahead of G2 at the owner's
request; waits for G3.** Principle: one model, two ways in (D-H04, vision-scope §2).

## Purpose

Make a harness with no schematic page (an extension harness, a repair harness, a customer's wire list): connectors and wires
added in the harness view are ordinary devices and wires of the project.

## Requirements met

HR-80…HR-82.

## How EPLAN and Capital do it, and what dcad chooses

Capital lets a harness design be drawn directly, with no logic design, and keeps it apart from any logic. EPLAN needs the
schematic first. dcad allows both, in one model: what is added directly is in the Devices and Wires tables and can be drawn
on a page later.

## Behaviour

**DE-01 Add connector.** In a harness (its topology, wire table or charts) ▸ *Add connector*: a new device from a part
(tag proposed by its product group, X71) or with no part (a pin count; a temporary device, ADR 0023 §3), or an existing
device's connector port. Its connector end is assigned to this harness; on a topology it is put in *Not placed*.

**DE-02 Add wire.** *Add wire* ▸ pick a cavity (in a chart, or a connector on the canvas then its cavity) ▸ pick the other
▸ the wire takes the next number and the project's last colour and size (as on the schematic, `WireDefaults`). Chains:
after one wire the next starts. *X71:1 → B7:1, X71:2 → B7:3, X71:3 → B7:4.*

**DE-03 Paste a wire list.** Rows pasted into a harness's wire table: From (`X71:1`), To, then optional number, colour, size,
type, length. Unknown device tags are listed first with *Make devices with no part* / *Cancel*; unknown pins of a part are
errors; the whole paste is one step or nothing (as the Devices table's paste).

**DE-04 Drawn on no page.** A device or wire that no page draws is a notice (DATA002 for devices exists; a wire rule in
[checks.md](checks.md)); the project can turn both off (*This project has harnesses made directly*). Never an error.

**DE-05 Drawing it later.** The device is in the Devices navigator and can be placed (its pieces dragged onto a page). A
wire tool drawn between two pins that already have a wire between them uses that wire instead of making a second one (it asks
once: *Draw wire 3012 / Add a new wire*).

## Screens

*Add connector* dialog (part / no part / existing), *Add wire* picking in charts and on the canvas, paste in the wire table.

## Data and commands

| Command | Core | Change |
|---|---|---|
| `ADDCONNECTOR` | `AddDevice` (exists) + `AssignEnds` | MC-22 |
| `ADDWIRE` | `AddWire` (exists) | - |
| (paste) | one `Transaction` of `AddDevice` / `AddWire` | - |
| (wire tool on an existing wire) | `AddWireGraphic` for the existing wire | MC-54 |

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| DE-01 | W7 | add X71 from a part | X71 in the Devices table, X71's end in W7 |
| DE-03 | 3 rows, B7 unknown | paste, make devices | B7 with no part and the pins named in the rows (`1`, `3`, `4`); 3 wires; one step |
| DE-03 | a row with an unknown pin of X71's part | paste | nothing changes; the row is named |
| DE-05 | wire 3012 X71:1 → B7:1, both drawn on a page | draw a wire X71:1 → B7:1 | asks; *Draw wire 3012* adds a drawing of 3012, no new wire |

## Open questions

None.
