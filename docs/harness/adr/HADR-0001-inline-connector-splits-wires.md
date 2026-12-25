# HADR-0001 - An inline connector splits wires and cables

**Status:** Accepted at G2, 2026-12-25 (D-H68); proposed 2026-12-23. From the owner's decisions D-H27 ("Giắc nối giữa -> Cách a") and D-H35 ("Giắc nối giữa
đều như bạn đề xuất"); the details here are the agent's.

## Context

A wire from the ECU A1 (harness W2, cabin) to valve Y1 (harness W3, rear) cannot be built as one wire: the shop makes W2 and
W3 apart and they meet at an inline connector X20. The shop needs two real wires, each with its own harness, terminals, length and cut list row.
The same holds for a cable: a CAN cable from the ECU (W2) to a sensor at the rear (W3) is two cable pieces meeting at X20.

dcad's model is device-centric (ADR 0001): a wire is between two pins. An inline connector is already a device with no
part whose functions join `M.n` and `F.n` (ADR 0023 §3, `ConnectionDevices.Inline`), so the nets pass through it.

## Decision

1. *Insert inline connector* replaces the wire `W` (A1:X2.5 → Y1:1) by two wires in one transaction: `W'` (A1:X2.5 → X20:M.3)
   and `W''` (X20:F.3 → Y1:1). The half facing `W`'s end A is `M`; *Swap halves* changes it.
2. Both pieces keep `W`'s number (they are one run, HADR-0002), colour, size, type, signal name, marker text, twist and
   shield groups, option expression and extension data. Per end data goes with its end (`EndA` to `W'`, `EndB` to `W''`).
   Cleared: `W`'s harness put by hand (the halves of X20 now decide), `LengthOverrideMm` (each piece has its own length),
   segments of `RouteViaSegments` that are not in the piece's harness's topology.
3. The halves get their harness: `M` the harness of `W`'s end A, `F` that of end B (by hand, as an assignment). Several
   wires can go into one connector at once; free cavities are proposed in order (HR-20).
4. On the schematic, where `W` is drawn, the connector is drawn as a **small inline mark** (a symbol instance of a built-in
   mark symbol for the cavity's function) that splits the drawn line into the two pieces' drawings. The engineer may replace
   the mark by a full connector symbol later, or hide marks in print (a drawing setting). No drawing ever stands for two
   wires, so the project's rule that a drawing draws one wire between its own pins stays as it is.
5. A **cable** passing the connector is split the same way: two cables, one per harness, tags proposed `W10.1` / `W10.2`,
   each core split into two pieces. The shield is a core (`SH`, D-H44): it either goes on through a cavity of the connector
   (split like any core) or ends on each side, on a pin or stud (grounded) or on a wire end (free).
6. *Remove inline connector* joins the pieces back into one wire (or one cable) in one transaction. Values that differ
   between the pieces are asked first, side by side, with the piece at end A as the default (D-H39); none differ, no
   question.
7. A bulkhead connector with a part does the same through its part's `dcad/inline-connector` functions (D-H19).
8. *Delete* on an inline connector with no part runs *Remove inline connector* (it joins the pieces) instead of deleting
   the device with its wires, as deleting any other device does; it asks first.

## Consequences

- The harness tables, checks and tests need no special case: every wire has two ends on pins, one harness, one length.
- Wires of a run share a number; the validator's uniqueness rule changes (HADR-0002).
- The schematic gets more wires and a mark symbol; *Colour by harness* shows the two pieces in their colours.
- Undo restores `W` exactly, ids included, as every transaction does.
- Both halves may be in the same harness (a service connector inside one harness): valid; the pieces share the harness and
  the number, and that harness's test table still ends at the connector.

## Alternatives considered

| Alternative | Why not |
|---|---|
| One wire that "passes through" a list of connectors (as a logical wire does in Capital Logic before harness transfer) | The pieces need their own harness, terminals, lengths and rows; every reader of a wire would have to cut it in pieces itself, and the device-centric rule (wires end on pins) would have exceptions |
| Pieces numbered `1023a` / `1023b` (the old `docs/06-harness-engine.md` §4) | The owner chose one number on both sides (D-H09); the harness tells the pieces apart |
| No drawing of the connector at all, one drawn line for both pieces | A drawing would stand for two wires; selection, cross-references and the validator would need a run-aware special case |
| A cable may not pass an inline connector (D-H32 before D-H35) | A CAN cable crossing harnesses is common; it could never pass the checks |

## References

D-H09, D-H19, D-H27, D-H35, D-H37, D-H39; ADR 0001, ADR 0023 §3; [domain-model.md](../2-design/domain-model.md) §8, §9;
[derived-data.md](../2-design/derived-data.md) §5.
