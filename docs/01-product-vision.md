# 01 — Product Vision

## One sentence

> Draw like AutoCAD, store like Zuken E3, grow toward Siemens Capital — free and open source.

## Problem

Small and mid-size vehicle builders, harness shops, bus/special-vehicle body builders,
EV conversion shops, agricultural/construction machine makers, Formula Student teams and
universities design vehicle wiring with **AutoCAD / AutoCAD Electrical + Excel**.
The drawing holds no reliable connectivity data, so wire lists, connector tables, BOMs and
harness drawings are produced by hand and drift out of sync.
Professional tools (Capital, E3.series, VeSys, EPLAN Harness proD) are expensive and heavy.

## Target users (in priority order)

1. Harness shops and small vehicle/body builders (currently AutoCAD + Excel).
2. EV conversion, motorsport, Formula Student teams.
3. Education (vocational schools, universities).
4. Engineers at larger companies who need a lightweight viewer/editor that speaks KBL/VEC (later).

## Core value

1. **Device-centric model**: devices are declared and configured first; schematics connect
   their pins; the model is the single source of truth.
2. **Harness derived from the schematic**: assign wires to harnesses, route over a topology,
   get lengths, connector tables, BOM, formboard — without redrawing.
3. **Familiar CAD interaction**: command line, snaps, grips, AutoCAD-like aliases.
4. **Open data**: text-based, documented, git-friendly project format; open component library.

## In scope (v1.x)

- 2D schematic editor (multi-sheet, symbols, wires, splices, grounds, off-page references, cross-references).
- Device manager and wire list as editable tables; Excel import/export.
- dcad component library (parts, ports, pins, connector housings, terminals, seals, wire types) and auto-generated symbols.
- Harness: assignment, topology (nodes/segments), routing, lengths, bundle diameter, inline connectors, connector tables, BOM, formboard drawing.
- Output: PDF, DXF, Excel reports, CSV cut list.
- Shop floor documents: formboard (1:1 tiled or dimensioned), connector charts with face views, splice sheet, test table, labels.
- Library sharing: project-embedded parts, `.dcadlib` packages, company/community library sources.
- Revisions/release with locked wire numbers; autosave and backups.
- Privacy: no telemetry; network only on explicit user action.
- DXF/DWG import (underlay first, conversion later).
- Basic DRC.
- **v1 is automotive only** (ADR 0014), including **ECUs and vehicle controllers**: pinouts, I/O channels
  and I/O lists, load-vs-output checks, CAN/LIN/Ethernet networks (ADR 0015). Industrial automation
  and panel layout come later as plugins ([15-extensibility.md](15-extensibility.md)).
- UI in English and Vietnamese. Windows, Linux, macOS.

## Later (v2+)

- Variants/options UI (the model supports `variantExpr` from day one).
- KBL (VDA 4964) / VEC (VDA 4968) import/export.
- Panel / fuse-relay box layout.
- External plugin loading, scripting (C# / Python).
- Vendor library importers (EPLAN EDZ, AutoCAD Electrical catalogs, KBL/VEC parts).
- Electrical calculations (voltage drop, fuse sizing).

## Non-goals

- 3D harness routing in the vehicle body.
- PLM / multi-user server database.
- Replacing Capital at large OEMs.
- PCB design.

## Success criteria for v1.0

- A user can model a realistic vehicle circuit set (≈50 devices, ≈300 wires, 3 harnesses)
  and produce correct wire lists, connector tables, BOM and formboard PDFs.
- Opening/saving a 300-wire project < 1 s; panning a sheet with 10k primitives stays at 60 fps on a mid-range laptop.
- Project files diff cleanly in git.
