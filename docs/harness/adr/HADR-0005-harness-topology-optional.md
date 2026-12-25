# HADR-0005 - A harness may have no topology; cabinet wiring is a harness

**Status:** Accepted at G2, 2026-12-25 (D-H68); proposed 2026-12-23. From D-H11 and D-H25 ("Ok"), D-H33 ("Được"), D-H34 ("Thêm bước 3b").
**Changes** the invariant "every harness has a topology" (`Harness.TopologyId` required, `HARNESS_TOPOLOGY_MISSING`).

## Context

The company makes harnesses laid on a board (branches, lengths) and cabinet wiring with no branches, where each wire has a
length, possibly unknown until it is measured on site (D-H11). The owner wants one concept for both (D-H25). Today every
harness must have a topology.

## Decision

1. `Harness.TopologyId` is optional. *Add topology* makes an empty one (or a draft, HR-61); *Remove topology* deletes it
   after asking whether to keep each wire's computed length as its own length (`LengthOverrideMm`), so nothing measured is
   lost. Both are one undo step.
2. Without a topology a wire's `LengthOverrideMm` is its length and may be empty; with one it overrides the computed length
   ([derived-data.md §9](../2-design/derived-data.md)). The field keeps its name in code and files; its meaning is told
   by the harness.
3. `Harness.CabinetId` says the harness belongs to a cabinet. It drives step 2 of an end's harness and step 3b of a wire's
   ([derived-data.md §2, §3](../2-design/derived-data.md)).
4. Where wires of a harness with a topology enter a cabinet the topology has an `Entry` node naming the cabinet (gland,
   grommet); each end inside it has an `InsideLengthMm` (D-H33).
5. Ends on a harness with no topology have no node; the checks "end not placed" and "wire with no path" do not apply to it.

## Consequences

- Every reader of `Harness.TopologyId` handles null; the validator keeps "a topology belongs to one harness".
- The harness tables, cut list and checks work the same with or without a topology; only lengths differ in origin.

## Alternatives considered

| Alternative | Why not |
|---|---|
| A separate "wire set" concept for cabinet wiring | Two concepts the owner did not want (D-H25); a set that later gets branches would change kind |
| Cabinet wiring as a harness with a dummy star topology | Lengths per wire would be lengths of fake segments; empty lengths impossible |

## References

D-H11, D-H25, D-H33, D-H34; [domain-model.md](../2-design/domain-model.md) §3, §4, §7.
