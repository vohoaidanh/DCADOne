# Area: connectors (the ends)

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H88, D-H89, D-H92, D-H95). Model: [domain-model.md](../2-design/domain-model.md) §5, §6, §8; [HADR-0003](../adr/HADR-0003-wire-ends-for-spare-wires.md),
[HADR-0009](../adr/HADR-0009-terminals-without-a-housing.md).

## Purpose

Everything the shop fits at a wire's end: housings with cavities, terminals and seals, cavity plugs, ring terminals on studs,
ferrules on terminal blocks, splices, the joints of flying leads, spare wires, bridges; and the connector chart that lists it.

## Requirements met

HR-50…HR-59, HR-133, HR-154, HR-175, HR-178, HR-179.

## How EPLAN and Capital do it, and what dcad chooses

| | Capital | EPLAN | dcad |
|---|---|---|---|
| Terminals and seals | Chosen by fit rules from the library (wire size, insulation, cavity), auto-selected | Plug definition with pins; accessories by part | Proposed from the housing's cavity, the wire's size and outer diameter; *Auto-fill* sets those with one choice (HR-53) |
| Pins drawn apart | Connector pins as separate symbols | Plug pins placed one by one, a plug definition | Each pin a `dcad/terminal` function, drawn alone or in groups (D-H12) |
| Studs, tabs, screws | Ring terminals as small connectors | Terminals / ground points | Terminals without a housing, one list per end (HADR-0009) |
| Spare wires | Wire with a dead end | Not usual | A wire to a wire end device (HADR-0003) |

## Behaviour

**CN-01 Connector charts.** The window of a connector, its table on the drawing and *Tables ▸ Connectors* show the same rows: header (end tag,
device, housing part, the device's connector part, view side, harness) and one row per cavity: Cavity, Pin, Wire, Colour,
Size, Terminal, Seal, Far end (the pin at the other end: `K3:87`, `X20.M:3`, `GP1:4`; a splice by its tag; D-H102), Note (*twisted with 1024*). Cells edit in place;
empty cavities are shown with their plug or *spare*.

**CN-02 Housing.** Proposed from the device port's mating parts (`MatingPartIds`): one → *Auto-fill* takes it; several → a choice; the housing chosen for another device of the same part and port is offered
first (HR-51). **None known** (D-H95): *Choose a housing* lists those of the library with at least as many ways as the port has pins, the closest first, narrowed by maker, family and sealed or not; *Remember
for this part*, ticked, writes it to the part in the user's library, so the next device has it. *A1 and A2 are both `controller-mobile-50`: X1's housing chosen for A1 is proposed for A2.X1.*

**CN-03 Cavity numbers.** A cavity is numbered like its pin (D-H15). If the housing's cavities are named otherwise (pins
`A1…A12`, cavities `1…12`, or letters without I, O, Q), *Map cavities* shows pin → cavity proposed by order, editable; a cavity used twice is refused.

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

**CN-08 Ends without a housing** (D-H88, HADR-0009). A stud, a tab, a screw, the lead of a lamp: each wire there has its own terminal - ring, push-on, fork, one-way connector, ferrule -, offered by what it lands
on and by the wire's size, by *Auto-fill* too. The window shows the device's contact with its terminals as they stand on it: a stud with its rings in stacking order, dragged to reorder; tabs or screws side by
side. *Share* puts wires of one harness in one terminal, *Own* takes them apart. *Lands on* says what it is (`M8`, `tab 6.3`); where nobody said it, the field is open and every size is offered. Errors: wires of two
harnesses in one terminal, more on a stud than it takes, a hole that does not match. *GP1: four rings, W1 ×3 (two sharing), W2 ×1; limit 4. Starter F of the telehandler: five wires, 3/8 inch and No. 10.*

**CN-09 Terminal blocks.** Its clamps are ends without a housing: a ferrule for each wire (a twin ferrule for two), of the harness of that wire, on the drawing of every harness that has wires on it.

**CN-10 Splices.** A splice's sleeve part is proposed from the sum of its wires' sizes and their count (`SpliceData`); its
harness is its wires'; wires of two harnesses in a splice are an error (D-H31). Splice list: outputs area.

**CN-11 Flying leads.** A device whose port is `FlyingLead` shows its leads in the chart with the joint part (butt splice)
that joins each to its harness wire; its harness is the wires' (D-H29). A connector at the end of a device's leads is a
`Connector` port like any other.

**CN-14 A component built into the harness** (D-H92). A diode, a resistor, an inline fuse holder is a device on the schematic like any other; *Built into the harness* in its Properties is ticked by its product group.
On the harness it lies in a bundle, put and slid like a splice (TP-06), its leads joined by crimps or a splice; it is in the harness's drawing and bill of materials. *Diode V3 across the coil of K2, in the
trunk of the cab harness.*

**CN-15 Wires as things** (D-H89). A click selects the wire: on its row in the list *Wires*, on its row in a table, on its tail at an end, on its line when it is marked; Shift takes a range in the list, Ctrl one more or
less, *Alike* all of the same size, colour, type or signal, or to the same part. Its way along the bundles lights up. In the small bar and the right panel: *Size, Colour, Type, Terminal*; with several, a value
they do not share says *varies*; each change is one step for all of them, on the schematic and in every harness of the run, and says how many terminals no longer fit. A double click opens the window of the wire:
both its ends as they are, strip, allowance, loop, and what its cut length is made of. A core has its cable's size and colour.
**Finding:** the box over the list takes words that must all hold: `17`, `WH`, `1.5`, `16awg`, `>2.5`, `J4`, `starter`, *no terminal*, *length open*, *no path*; chips under it say what there is and how many. *Select these n* or Ctrl+A
takes what was found. *`10awg no terminal`: five wires, one ring chosen for all.*

**CN-12 View side.** Each block prints its housing's view side (*viewed from the wire side*) and, when the housing part has
cavity positions, a face picture with the cavity numbers; else a grid by cavity order (HR-50).

**CN-13 A part change.** When a device's part changes, its chart compares old and new cavities: kept, renumbered, gone; wires
on pins that are gone are marked (existing `ChangeDevicePart` keeps cavities that stay).

## Screens

The windows of a connector, of an end without a housing, of a wire; the list *Wires*. In the window of a connector: *Spare wire* on an empty cavity, *Bridge* on two or more that are picked (Shift), *Map
cavities*; these three are drawn in the mockup before their step (D-H93).

## Data and commands

| Command | Core | Change |
|---|---|---|
| `HOUSING <part>` | `SetHousing` | MC-28 |
| `AUTOFILL` | `AutoFillCavities` | MC-28, MC-42 |
| (cell edits) | `SetCavity` | MC-28 |
| `SPAREWIRE` | `AddSpareWire` | MC-25, MC-07 |
| `BRIDGE` | `BridgeCavities` | MC-28 |
| `SHARETERM`, `OWNTERM`, (drag) | `ShareTerminal`, `OwnTerminal`, `MoveTerminal`, `SetDirectTerminal` | MC-27, MC-04 |
| `WIRESIZE`, `WIRECOLOUR`, `WIRETYPE`, `WIRETERM`, `FINDWIRE` | `UpdateWire` for many, `SetCavity`, `SetDirectTerminal` | - |

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| CN-02 | A1.X1 has housing H; A2 same part | open A2.X1 | H is proposed first |
| CN-04 | 42 cavities, 38 with one fitting terminal | auto-fill | 38 set in one step; 3 *choose*; 1 *no fitting part* |
| CN-05 | sealed 12-way housing, 9 wires | (chart) | 3 cavities show the plug; the BOM counts 3 plugs |
| CN-06 | empty cavity 12 of Y1.X1 | spare wire | wire + `DE1`, length 300, test row *insulated* |
| CN-07 | cavities 1, 3, 4 | bridge | wires 1–3, 3–4, both in the chart, one step |
| CN-08 | GP1 limit 4, four rings | a fifth wire of W2 | proposed ring 5 shown; check *too many rings* |
| CN-08 | the frame harness of the reference machine | *Auto-fill* | 55 of its 61 terminals set, 6 *size not known* (K, W, Y); its bill of materials has 26 one-way connectors and 7 rings of 1/4 inch, as the maker's |
| CN-15 | five wires of two harnesses selected | size 2.5 | one step; both harnesses and the page show it; terminals that no longer fit are counted |
| CN-15 | `>2.5` in a harness with wires of 1.5, 4 and 6 mm² | (find) | the 4 and the 6; *no terminal* after *Auto-fill*: none |
| CN-14 | a diode in the trunk | (bill of materials) | one diode, its crimps; the schematic unchanged |
| CN-10 | splice of 8 × 2.5 mm² | (proposal) | a sleeve with `CsaMaxMm2 ≥ 20` and `WiresMax ≥ 8`, else *no fitting part* |

## Open questions

None.
