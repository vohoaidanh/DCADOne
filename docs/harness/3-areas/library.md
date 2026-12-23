# Area: library

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23 written ahead of G2 at the owner's
request; waits for G3.** Model: [domain-model.md](../2-design/domain-model.md) §10.

## Purpose

The parts the harness needs and the data in them, how they are made and edited (the Library module's component editor), and
which ones dcad ships.

## Requirements met

HR-35, HR-59 (flying leads), HR-110, HR-111; HR-112 (company part codes) is later (Q-H03).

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

**LB-02 Device parts.** A connector port names its mating housings; a stud port its thread (`StudSize`) and ring limit
(`MaxRings`); a terminal block's ports are `Terminal`; a bulkhead's two ports are *Inside* / *Outside* with one
`dcad/inline-connector` function per pin pair; a connector part has one `dcad/terminal` function per pin (D-H12); a device with
flying leads has a `FlyingLead` port and, if its leads end in a connector, that connector's port.

**LB-03 Holders.** A holder part lists its slots: id, holder pins in the order of the plugged device's pins, product groups it
accepts; its `Short` links join slot pins to its connector pins (HADR-0004). *A20: slots 1…12, `S3.1`/`S3.2`; `S3.2` ↔ X1:5.*

**LB-04 A relay with its own socket.** One device of two parts (D-H14): the relay part and the socket part; the socket's ports
say what the harness sees (CB-11).

**LB-05 Editing.** The Library module's component editor gets sections for the new data (slots, port side and stud data,
splice, protection, gland), as `IPartSectionContribution`s and edits (`IPartEdit`, D-76…D-81); the harness module does not edit
parts.

**LB-06 What dcad ships.** Only parts entered by hand from a datasheet that `library/README.md` names (the rule of F3); a part
nobody could check stays out. The first set: the housings, terminals and seals of the trial drawing's connectors, two cable
parts, ATO / mini fuse holders, common ring terminals and ferrules, conduits NW 7…NW 29, PG / M glands. Each part with its
datasheet line, tested by `BundledPartsTests`.

## Screens

Component editor sections (Library module): Slots, Port (side, stud), Splice, Protection, Gland.

## Data and commands

Library data: MC-09, MC-12, MC-56; part sections in the Library module (`Dcad.Modules.Library/PartEditor`).

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| LB-02 | a bulkhead part | validate | two ports *Inside* / *Outside*, one inline function per pin pair, else a part check |
| LB-03 | holder A20 | plug F3 into slot 3 | the real end of F3:2 is X1:5 |
| LB-06 | the bundled library | `BundledPartsTests` | every harness part names its datasheet |

## Open questions

- Q-H03 (company part codes) stays open for the whole project.
