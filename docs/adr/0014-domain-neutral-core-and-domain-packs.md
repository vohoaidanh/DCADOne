# ADR 0014 — Domain-neutral core, domain packs as plugins; v1 = automotive

- Status: Accepted (2026-10-18)

## Context
Industrial automation schematics and panel layouts share most concepts with automotive work
(devices, pins, wires, cables, sheets, cross-references, DRC, BOM) but add domain specifics.
The maintainer decided v1 focuses on automotive only.

## Decision
- The core model stays domain-neutral: Device, Part, Port, Pin, Wire, **Cable**, Net, Sheet,
  Harness/Topology, Variant, `Part.Mechanical` (optional), extension data (ADR 0013).
- Automotive features are first-class in v1 (harness, ECU I/O, vehicle networks — ADR 0015).
- Industrial automation (potential rails, logical connections with wire generation, IEC 81346
  multi-level tags, terminal strips, industrial PLC racks) is a **v2 domain pack**.
- Panel layout is a **post-v1 domain pack** reusing the topology/routing engine.
- Logical connections + wire generation will be added to the core in v2 as a second wiring mode;
  the v1 model (explicit physical wires) remains the default and must not be broken by it.

## Consequences
+ v1 scope stays focused; future domains do not require a rewrite.
− A few "hooks" (Cable, Mechanical, extension data, UI contribution interfaces) are built in v1
  before their main consumers exist — kept minimal and covered by tests.
