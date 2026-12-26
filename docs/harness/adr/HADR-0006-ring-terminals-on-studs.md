# HADR-0006 - Ring terminals are stacked on the stud's end

**Status:** Superseded by [HADR-0009](HADR-0009-terminals-without-a-housing.md), 2026-12-26 (D-H88); a ring is one of its cases. Accepted at G2, 2026-12-25 (D-H68); proposed 2026-12-23. From D-H16 ("giới hạn số cos") and D-H30 ("có thể phân tuỳ chỉnh").

## Context

A ground stud on the chassis takes ring terminals of several harnesses, stacked in an order; several wires of one harness
may share one ring or have one each, decided per stud; a stud takes a limited number (D-H16, D-H30). The stud belongs to no
harness, the rings do (D-H29).

## Decision

1. The harness end of a stud port (or of a ground point's port) has `Rings`, a list in stacking order. A ring has an id,
   its wires, its ring terminal part and its node on its harness's topology
   ([domain-model.md §6](../2-design/domain-model.md)).
2. A ring's harness is its wires' harness; wires of two harnesses in one ring is a check (error).
3. A wire on a stud that no ring lists has a ring of its own, proposed at the end of the stack and shown as proposed;
   *Share ring* / *Own ring* and drag in the stud's table change the stack (one step each).
4. The limit is the stud port's `MaxRings` (part) or the ground point's value `maxRings`; more is an error (HR-56).
5. The ring terminal's hole is checked against the stud's `StudSize` (HR-92).

## Consequences

- No new devices: wires keep ending on the stud's pin, so the schematic does not change when rings are shared or reordered.
- The BOM counts ring terminals per ring, not per wire.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Each ring terminal a one-cavity "connector" device mating with the stud (Capital's way) | Wires would end on ring devices, not on the stud: sharing a ring would rewire the schematic |
| Terminal part per wire end, no rings | Sharing a ring and stacking order could not be said |

## References

D-H16, D-H29, D-H30; HR-56, HR-92.
