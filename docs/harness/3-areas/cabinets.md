# Area: cabinets

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23 written ahead of G2 at the owner's
request; waits for G3.** Model: [domain-model.md](../2-design/domain-model.md) §3, §4, §10; [HADR-0004](../adr/HADR-0004-slots-and-plugged-devices.md),
[HADR-0005](../adr/HADR-0005-harness-topology-optional.md).

## Purpose

Cabinets and boxes built from a few blocks (vision-scope §4 item 3a): devices put in a cabinet, cabinet wiring as a harness,
bulkhead connectors and glands on the wall, entry nodes on the outside harness, holders with slots that devices plug into.

## Requirements met

HR-03, HR-23, HR-30…HR-36.

## How EPLAN and Capital do it, and what dcad chooses

| | Capital | EPLAN | dcad |
|---|---|---|---|
| Devices in a cabinet | Devices carry a location / enclosure | Mounting location (`+A30`) structure identifier, and a panel layout | `ParentId` = put in (D-H11); location follows the cabinet unless the device has its own |
| Cabinet wiring | Usually a separate design or not done | Wiring lists with lengths from the panel layout | A harness with no topology that belongs to the cabinet; lengths per wire, may be empty (HADR-0005) |
| Fuse box | A device with slots / cavities | Device with sub-devices placed in it | Holder with slots; each fuse a device of its own, plugged into a slot (HADR-0004) |
| Bulkhead | A connector with two mating sides | A plug with two plug definitions | A device with two connector ports, inside and outside (D-H19) |

## Behaviour

**CB-01 A cabinet.** Any device can be a cabinet: the one other devices are put in. *New device A30, product group
"Enclosure", no part needed.* The Devices navigator (Schematic module) shows *A30 ▸ K1, K2, K3, A20 ▸ (slots)*.

**CB-02 Put in cabinet.** Select devices ▸ *Put in cabinet ▸ A30* (or drag them onto A30 in the navigator); *Take out of
cabinet*. One step for all. A device put in A30 shows A30's location unless it has one of its own; its harness ends may now
take A30's harness (derived-data §2 step 2).

**CB-03 Cabinet wiring.** A30's Properties has *Wiring harness*: *New…* makes `A30-W` "A30 wiring", no topology, belonging to
A30 (or an existing harness is chosen). From then on, wires with both ends inside A30 go to A30-W (step 3b), and connectors of
devices inside A30 propose A30-W. *F3:2 → XT2:4 is in A30-W with no assignment.*

**CB-04 Bulkhead connector.** A device whose part has two connector ports marked *Inside* and *Outside*, with one
`dcad/inline-connector` function per pin pair. Put in A30: the inside half proposes A30-W, the outside half takes the
location's default or a harness by hand. Each half has its housing, chart and view side (D-H19). Wires through it are runs
(one number each side, HADR-0002). *X10, 12 pins, plugs on both sides: X10.IN in A30-W, X10.OUT in W3.*

**CB-05 Entry node.** An outside harness meets the wall of A30 at a node of kind `Entry`, made by Quick start or by adding
*A30 wall* from the parts; it has no gland until one is put in. A wire of that harness whose end is on a device inside A30 (XT2, not a bulkhead half) ends at the entry node;
its *Inside A30* length is a column of the harness's wire table, may stay empty, and is added to its cut length (D-H33).
*Gland* (tools, *Attach*) dropped on the wall puts a gland there; dropped anywhere else on the harness it adds a bundle that ends in
one more entry. Any number may be put on. The Properties of a gland list the wires into A30 with a tick for those that go through
it: a tick brings the wire here, taking it away sends it by the nearest other entry; the cores of a cable go together; the only way in
cannot be unticked. A wire not ticked by hand goes in by the nearest entry of its harness, worked out again after every change
(D-H64). Taking the last gland off leaves the bare wall, so its wires still have a way in. The schematic draws no gland.
*Wire c from XT2:7 to B5 through PG16 in W3: path B5 → … → entry A30, inside 450 mm.* A harness that passes **through** a
cabinet (in by one gland, out by another, nothing wired inside) has two entry nodes of that cabinet joined by an ordinary
segment.

**CB-05a Deleting a cabinet or a holder.** Deleting A30 asks, then its devices are taken out of it, A30-W stays as a harness
belonging to no cabinet, entry nodes lose their cabinet; deleting A20 unplugs its devices (they stay in their circuits).

**CB-06 Glands.** The entry node's part is proposed from the diameter of what passes it: one cable's outer diameter, or the
bundle's (cables area HR-44), and follows it until the engineer fixes a size; sizes that do not hold it cannot be chosen. The BOM
lists each with its lock nut. *W10 Ø 9.8 → PG11 (clamping 5–10 mm).*

**CB-07 Plug into a slot.** A holder's part has slots (*A20: 12 slots for ATO fuses, connector X1 with 24 pins*). A device
is plugged in by *Plug into ▸ A20 ▸ slot 3*; a selection *F1…F12 ▸ Plug into ▸ A20 from slot 1* fills slots in order;
placing a fuse when the project has a holder with a free slot that accepts it asks *Plug F5 into A20 slot 6? Yes / Choose /
No* (the question can be turned off in Settings). One step each.

**CB-08 What a plugged device shows.** Its symbol shows its slot and the real pin as texts through its text fields: `A20/3`
and `X1:5` next to pin 2 (TextField, CR-19). Its wires stay drawn to its own pins; on the harness they end at the real end
(derived-data §6).

**CB-09 Moving and freeing.** *Plug into* another slot moves it; a taken slot asks *Swap with F7 / Cancel*. *Unplug* frees
the slot; deleting the device frees it. The schematic does not change (HR-33).

**CB-10 Slot overview.** Per holder (`harness.slots`): slot, accepts, device, value (`15 A`), page, real pins; free slots
marked; dragging a row to another slot moves the device. Printed with the box (outputs area).

**CB-11 A relay and its own socket.** One device with two parts (D-H14): the relay is the main part, the socket the second;
the socket's port kind says what the harness sees (`Connector`: a socket with a housing for crimped wires, takes a harness;
`Terminal`: a DIN-rail socket with screws, takes none).

**CB-12 The cabinet wiring's tables.** A30-W has a wire table (From, To, number, colour, size, type, terminals, length; empty
length shown as *on site*) and a cut list; with no topology there is no path and no *not placed* check (HADR-0005 §5).

## Screens

Devices navigator cabinet tree and *Put in cabinet* (Schematic module, by command); cabinet Properties *Wiring harness*;
topology *Make entry*; *Plug into* menu and question; slot overview document; plugged texts on symbols.

## Data and commands

| Command | Core | Change |
|---|---|---|
| `PUTIN <cabinet>`, `TAKEOUT` | `PutInCabinet` | MC-30 |
| `PLUGIN <holder> [slot]`, `UNPLUG` | `PlugInto`, `Unplug` | MC-26 |
| `SLOTS <holder>` | (opens the overview) | - |
| `ENTRY <cabinet>` | `PlaceOnNode` + node kind | MC-02, MC-29 |

Holder and bulkhead parts in the library: MC-56 ([library.md](library.md)).

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| CB-02 | K1 in `chassis` with no location of its own | put K1 in A30 (`cabin`) | K1's location is `cabin`; undo restores |
| CB-03 | A30-W belongs to A30; F3, XT2 in A30 | draw F3:2 → XT2:4 | the wire is in A30-W, source *cabinet* |
| CB-04 | X10 in A30, `rear → W3` | assign nothing | X10.IN proposes A30-W, X10.OUT proposes W3 |
| CB-05 | wire XT2:7 → B5 in W3, entry node of A30 | set inside length 450 | cut length = path + 450 + allowances |
| CB-05 | W1 with wires 4 and 9 into A30, a gland in the wall | a second gland on M1's branch | 9 goes through it (nearer), 4 stays; tick 9 on the first: both there, its size grows |
| CB-05 | the same | take both glands off | the wall of A30 stays with 4 and 9 |
| CB-07 | F1…F12 selected, A20 with 12 free slots | plug from slot 1 | F1 in slot 1 … F12 in slot 12, one step |
| CB-08 | F3 in slot 3, `S3.2` linked to X1:5 | open X1's chart | cavity 5 holds F3's wire |
| CB-09 | F3 in slot 3, F7 in slot 5 | plug F3 into 5, swap | F3 in 5, F7 in 3; the pages unchanged |

## Open questions

None.
