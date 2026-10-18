# ADR 0001 — Device-centric, connection-explicit model

- Status: Accepted (2026-10-18)

## Context
Graphics-centric tools (AutoCAD Electrical) infer connectivity from geometry and cannot reliably
derive harnesses or handle variants. Data-centric tools (Capital) are powerful but hard to learn.

## Decision
- Users declare and configure **devices** (instances of library parts) first; schematic symbols are
  views of devices; a device may have several symbols (relay coil/contacts, split ECU).
- **Wires are objects referencing two pins** (`PinRef`); graphics are separate (`WireGraphic`).
- Device ports have **harness-side connectors** auto-created from mating parts.
- Harnesses are derived: assignment rules + topology + routing.
- Every entity carries an optional `VariantExpr` from day one.

## Consequences
+ Reliable wire lists, connector tables, BOM, harness lengths; future KBL/VEC mapping is natural.
+ Generative features (wire synthesis) can be added later without changing the core.
− More complex than "lines + attributes"; UI must make device creation fast (temporary parts, auto symbols).
