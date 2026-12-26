# Area: library

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H95, D-H97). Model: [domain-model.md](../2-design/domain-model.md) §10.

## Purpose

The parts the harness needs and the data in them, how they are made and edited (the Library module's component editor), and
which ones dcad ships.

## Requirements met

HR-35, HR-59 (flying leads), HR-110, HR-111, HR-188; HR-112 (company part codes) is later (Q-H03).

## How EPLAN and Capital do it, and what dcad chooses

Both keep housings with cavities, terminals with size ranges, seals, plugs and their fit rules in the library, and device
connectors naming their mating parts. dcad already has most of this data (`ConnectorHousingData`, `TerminalData`, `SealData`,
`CableData`, `WireTypeData`, `PortDef.MatingPartIds`); it adds what is missing below.

## Behaviour

**LB-01 Kinds of harness parts.** Product groups (library data, ADR 0023): housings, terminals (pin, socket, blade, ring,
fork, ferrule), seals, cavity plugs, wire types, cables exist or have their data; new groups: splice sleeves (`SpliceData`),
protections (tape, conduit, braided sleeve, heat-shrink; `ProtectionData`), clips and cable ties, grommets, glands
(`GlandData`), enclosures (cabinets), bulkhead connectors. Fuse and relay boxes are `electrical/distribution/fuse-relay-box`
(exists) with slots.

**LB-02 Device parts.** A connector port names its mating housings; a port without a housing what terminals land on (`ContactSize`: `M8`, `tab 6.3`) and a stud its limit
(`MaxTerminals`); a terminal block's ports are `Terminal`; a bulkhead's two ports are *Inside* / *Outside* with one
`dcad/inline-connector` function per pin pair; a connector part has one `dcad/terminal` function per pin (D-H12); a device with
flying leads has a `FlyingLead` port and, if its leads end in a connector, that connector's port.

**LB-03 Holders.** A holder part lists its slots: id, holder pins in the order of the plugged device's pins, product groups it
accepts; its `Short` links join slot pins to its connector pins (HADR-0004). *A20: slots 1…12, `S3.1`/`S3.2`; `S3.2` ↔ X1:5.*

**LB-04 A relay with its own socket.** One device of two parts (D-H14): the relay part and the socket part; the socket's port
of kind `Connector` is the housing of the relay's port, its cavities named as the relay's pins (CB-11).

**LB-05 Editing.** The Library module's component editor gets sections for the new data (slots, port side and stud data,
splice, protection, gland), as `IPartSectionContribution`s and edits (`IPartEdit`, D-76…D-81); the harness module does not edit
parts.

**LB-06 What dcad ships.** Only parts entered by hand from a datasheet that `library/README.md` names (the rule of F3); a part
nobody could check stays out. The first set: the housings, terminals and seals of the trial drawing's connectors, two cable
parts, ATO / mini fuse holders, common ring terminals and ferrules, conduits NW 7…NW 29, PG / M glands. Each part with its
datasheet line, tested by `BundledPartsTests`.

**LB-08 Making harness parts** (D-H95, HR-188). *New part* has the kinds *Housing, Terminal, Seal, Cavity plug, Cable*, a form each, no drawing: a housing has its ways, their names (`1-12`, `A-X` without I, O, Q),
rows on the face, sealed or not, which terminals and which plug go in, which side one looks at; a terminal its kind, what it lands on or the family of cavity, wire sizes, insulation, strip length; a seal its
diameters; a cable its cores with colour or number and size, outside diameter, shield. The same columns come from a CSV file, so a maker's list goes in at once. Checked as any part (`BundledPartsTests` for dcad's own).
*A 6-way DTM plug: ways 6, rows 2, sealed, terminal family size 20, plug of size 20: a minute.*

**LB-07 Room for making parts later** (D-H62, HR-161). Not built in v1; what v1 builds must not stand in its way:
1. *The picture comes from the data.* The face of a housing is read in one place, from `Cavities[].Position`, `SizeMm`,
   `FaceOutline` and `FaceViewDirection` (already in Core); a housing without places is a grid in the order of its cavities. The
   Properties window and the print use this one reader, nobody else looks at the fields.
2. *A terminal is drawn by its kind* (`TerminalKind`) and sizes, from a list of pictures by kind that an add-on can add to.
   The pictures on the harness drawing (a connector, half of an inline connector, a ring, a splice, a gland, a clip, a grommet)
   are such a list too, by what stands there (TP-07), never by a certain part; a part may later name a picture of its own.
3. *Editing stays in the Library.* The later form is one more `IPartSectionContribution` over `IPartEdit` (LB-05), its free drawing the
   kit `Dcad.Drawing` (ADR 0022). The harness opens a part by command name (`EDITPART <id>`), it never writes one.
4. *A part that changes is met as any library update is* (`UPDATEPARTS`); cavities are found by their id, so the wires stay.

## Screens

Component editor sections (Library module): Housing, Terminal, Seal, Cable, Slots, Port (side, contact), Splice, Protection, Gland.

## Data and commands

Library data: MC-09, MC-12, MC-56; part sections in the Library module (`Dcad.Modules.Library/PartEditor`).

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| LB-02 | a bulkhead part | validate | two ports *Inside* / *Outside*, one inline function per pin pair, else a part check |
| LB-03 | holder A20 | plug F3 into slot 3 | the real end of F3:2 is X1:5 |
| LB-08 | an empty user library | a 6-way housing, its terminal and seal by the forms; ten housings from a CSV | chosen on a harness, in its bill of materials; the CSV exported is the one read |
| LB-06 | the bundled library | `BundledPartsTests` | every harness part names its datasheet |

## Open questions

- Q-H03 (company part codes) stays open for the whole project.
