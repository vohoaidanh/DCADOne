# HADR-0003 - Spare wires end on a wire end device

**Status:** Accepted at G2, 2026-12-25 (D-H68); proposed 2026-12-23 by the agent from D-H17 ("đúng") and review finding 10.

## Context

A spare wire is crimped into a cavity at one end; the other end is folded back and taped, to be used later (D-H17). The
model says every wire has two ends on pins (`Wire.A`, `Wire.B` required, ADR 0001). A spare wire has no second pin.

## Decision

1. The free end lands on a **wire end** (dead end): a device with no part made of one built-in function `dcad/wire-end`
   with one point (`P.1`), made only by `ConnectionDevices` like a splice (ADR 0023 §3). It is tagged by the project's tag
   rule with the letters `DE` (`DE1`, `DE2`…).
2. *Spare wire* on a cavity of a connector chart (or on a pin in the schematic) makes the wire and its wire end in one step;
   the wire takes the next number and the project's spare wire values (colour, size, length).
3. The wire end's harness is its wire's; on a topology it is placed on a node (its harness end's `NodeId`), so the spare
   wire has a path and a cut length like any other.
4. Nets: the wire end is a member of its wire's net and joins nothing else. Checks treat it as "insulated, not
   connected": no "unconnected pin" warning, no "net with one wire" warning. The continuity test lists the spare wire with
   the expected result *insulated* (isolation test), not continuity.
5. On the schematic a spare wire is usually not drawn; if it is, the wire end has a small end-cap symbol. It is listed in
   the Devices table under *Connection devices* (hidden by default, as splices).
6. Deleting the wire deletes its wire end; a wire end with no wire or two wires is invalid (`WIRE_END_ONE_WIRE`).

## Consequences

- No reader of a wire meets a missing end: nets, numbering, graphics, reports and the validator stay as they are.
- One more built-in function type (`dcad/wire-end`, Core `FunctionTypes`) and connection device kind.
- The Devices table filter for connection devices gains one kind.

## Alternatives considered

| Alternative | Why not |
|---|---|
| `Wire.B` optional | Every consumer of a wire (net builder, graphics, numbering, routing, reports, DRC, IO) assumes two pins; a large change for a rare case |
| A *spare* flag and both ends on the same pin | Breaks `A ≠ B`; the path and length of the spare wire could not be found |
| A spare wire as a note on the cavity, not a wire | The shop must cut, crimp and label it; it must be in the cut list, the BOM and the test table |

## References

D-H17, D-H38; ADR 0001; ADR 0023 §3; [domain-model.md](../2-design/domain-model.md) §8.
