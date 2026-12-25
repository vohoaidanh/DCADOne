# Area: connectors (the ends)

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23 written ahead of G2 at the owner's
request; waits for G3.** Model: [domain-model.md](../2-design/domain-model.md) §5, §6, §8; [HADR-0003](../adr/HADR-0003-wire-ends-for-spare-wires.md),
[HADR-0006](../adr/HADR-0006-ring-terminals-on-studs.md).

## Purpose

Everything the shop fits at a wire's end: housings with cavities, terminals and seals, cavity plugs, ring terminals on studs,
ferrules on terminal blocks, splices, the joints of flying leads, spare wires, bridges; and the connector chart that lists it.

## Requirements met

HR-50…HR-59.

## How EPLAN and Capital do it, and what dcad chooses

| | Capital | EPLAN | dcad |
|---|---|---|---|
| Terminals and seals | Chosen by fit rules from the library (wire size, insulation, cavity), auto-selected | Plug definition with pins; accessories by part | Proposed from the housing's cavity, the wire's size and outer diameter; *Auto-fill* sets those with one choice (HR-53) |
| Pins drawn apart | Connector pins as separate symbols | Plug pins placed one by one, a plug definition | Each pin a `dcad/terminal` function, drawn alone or in groups (D-H12) |
| Studs | Ring terminals as small connectors | Terminals / ground points | Rings stacked on the stud's end (HADR-0006) |
| Spare wires | Wire with a dead end | Not usual | A wire to a wire end device (HADR-0003) |

## Behaviour

**CN-01 Connector charts.** Per harness a document (`harness.charts`) with a block per end of the harness: header (end tag,
device, housing part, the device's connector part, view side, harness) and one row per cavity: Cavity, Pin, Wire, Colour,
Size, Terminal, Seal, Far end (`K3:87` or `X20:M.3`), Note (*twisted with 1024*, option expression). Cells edit in place;
empty cavities are shown with their plug or *spare*.

**CN-02 Housing.** Proposed from the device port's mating parts (`MatingPartIds`): one → proposed, *Accept* or *Auto-fill*
takes it; several → a choice; the housing chosen for another device of the same part and port is offered first (HR-51). *A1
and A2 are both `controller-mobile-50`: X1's housing chosen for A1 is proposed for A2.X1.*

**CN-03 Cavity numbers.** A cavity is numbered like its pin (D-H15). If the housing's cavities are named otherwise (pins
`A1…A12`, cavities `1…12`), *Map cavities* shows pin → cavity proposed by order, editable; a cavity used twice is refused.

**CN-04 Terminals and seals.** For each cavity the terminals its cavity accepts whose size range holds the wire's size (two
wires: their sum) and insulation range holds its outer diameter; for a sealed housing the seals the terminal accepts whose
range holds the wire's diameter. *Auto-fill* (harness or chart) sets every cell with exactly one choice; cells with several
are marked *choose*, cells with none *no fitting part* (a check). *42 cavities: 38 set, 3 to choose, 1 with none.*

**CN-04a One choice for many cavities.** The cells left with a choice are grouped by the same choice (same parts fit, same
wire size); the harness's checklist offers each group once: *10 × 1.0 mm² terminals, one of: S16 0.5-1 | S16 1-2*. One click
sets the group, one undo step. Learnt from Capital's parts selector and EPLAN's *AutoAttach*, which choose part by part; the
engineer usually decides per kind of wire, not per cavity. In the Harness Studio: *Auto-fill* (A) in the tool bar and the
checklist, the chart of the selected connector in its Properties, a *Terminal* and *Seal* column in the drawing's connector
tables (ui/studio-proposal.md §10).

**CN-05 Cavity plugs.** Empty cavities of a sealed housing take its cavity plug, shown in the chart and counted in the BOM;
nothing is stored (HR-54).

**CN-06 Spare wire.** *Spare wire* on an empty cavity makes a wire with the project's spare values (colour, size, length,
default 300 mm) and its wire end `DE1`, placed on the connector's node; in the cut list and test table like any wire, tested
*insulated* (HADR-0003).

**CN-07a Where a signal branches** (D-H53). A part lists the points where its signals branch, each with its wires and *Branch at…*:
any point of the same signal, or *Splice before* a cavity. *K1:87 feeds E1 by wire 17 and E2 by wire 18, both through X10 and
X20. Wire 18 branched before E1: 18 now runs from splice SP2 to E2 inside W3; X10 cavity 7 and X20 cavity 2 are free.* The
wire goes the way the signal goes: pieces up to the last connector both wires pass are dropped; on a way back each connector
gives a free cavity; through a cabinet wall it takes the signal's gland. A splice left with two wires goes and they become one.
Each choice shows its effect first (HR-145). Two wires in a sealed cavity are an error, fixed by *Splice before it*. EPLAN
decides the same at the T-node of the schematic.

**CN-07 Two wires in a cavity, bridges.** A second wire to a pin on the schematic asks *Splice / Two wires in this cavity /
Cancel* (D-H21, schematic-side). Two wires in one cavity need a terminal whose range holds both. *Bridge* on cavities 1, 3, 4
of a chart makes the shop's jumper wires 1–3 and 3–4 (D-H22), numbered in the net's way. A bridge built into a part is its
internal link, not a wire (D-H13).

**CN-08 Studs and ground points.** The studs document (`harness.studs`): per stud its rings in stacking order: ring, harness,
wires, ring terminal, node. Drag to reorder; *Share ring* (wires of one harness in one ring) / *Own ring*; a wire with no ring
is proposed at the end. Errors: wires of two harnesses in a ring, more rings than `MaxRings`, a ring hole not matching the
stud (`M6` on `M8`). *GP1: four rings, W1 ×3 (two sharing), W2 ×1; limit 4.*

**CN-09 Terminal blocks.** A `Terminal` port belongs to no harness; each clamp's ferrule (twin ferrule for two wires) is set in
a block of the charts of every harness that has wires on it, showing only that harness's rows.

**CN-10 Splices.** A splice's sleeve part is proposed from the sum of its wires' sizes and their count (`SpliceData`); its
harness is its wires'; wires of two harnesses in a splice are an error (D-H31). Splice list: outputs area.

**CN-11 Flying leads.** A device whose port is `FlyingLead` shows its leads in the chart with the joint part (butt splice)
that joins each to its harness wire; its harness is the wires' (D-H29). A connector at the end of a device's leads is a
`Connector` port like any other.

**CN-12 View side.** Each block prints its housing's view side (*viewed from the wire side*) and, when the housing part has
cavity positions, a face picture with the cavity numbers; else a grid by cavity order (HR-50).

**CN-13 A part change.** When a device's part changes, its chart compares old and new cavities: kept, renumbered, gone; wires
on pins that are gone are marked (existing `ChangeDevicePart` keeps cavities that stay).

## Screens

Connector charts document; studs document; the cell editors (housing, terminal, seal with their proposals first); *Map
cavities*, *Spare wire*, *Bridge* in the chart's row menu; harness end and ring property sections.

## Data and commands

| Command | Core | Change |
|---|---|---|
| `HOUSING <part>` | `SetHousing` | MC-28 |
| `AUTOFILL` | `AutoFillCavities` | MC-28, MC-42 |
| (cell edits) | `SetCavity` | MC-28 |
| `SPAREWIRE` | `AddSpareWire` | MC-25, MC-07 |
| `BRIDGE` | `BridgeCavities` | MC-28 |
| `SHARERING`, `OWNRING`, (drag) | `ShareRing`, `OwnRing`, `MoveRing`, `SetRingTerminal` | MC-27, MC-04 |

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| CN-02 | A1.X1 has housing H; A2 same part | open A2.X1 | H is proposed first |
| CN-04 | 42 cavities, 38 with one fitting terminal | auto-fill | 38 set in one step; 3 *choose*; 1 *no fitting part* |
| CN-05 | sealed 12-way housing, 9 wires | (chart) | 3 cavities show the plug; the BOM counts 3 plugs |
| CN-06 | empty cavity 12 of Y1.X1 | spare wire | wire + `DE1`, length 300, test row *insulated* |
| CN-07 | cavities 1, 3, 4 | bridge | wires 1–3, 3–4, both in the chart, one step |
| CN-08 | GP1 limit 4, four rings | a fifth wire of W2 | proposed ring 5 shown; check *too many rings* |
| CN-10 | splice of 8 × 2.5 mm² | (proposal) | a sleeve with `CsaMaxMm2 ≥ 20` and `WiresMax ≥ 8`, else *no fitting part* |

## Open questions

None.
