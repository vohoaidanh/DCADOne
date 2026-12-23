# Area: protection

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23 written ahead of G2 at the owner's
request; waits for G3.** Model: `Segment.Protections`, `TopologyNode.PartId` ([domain-model.md](../2-design/domain-model.md) §4).

## Purpose

Cover segments (tape, conduit, braided sleeve, heat-shrink) and fix the harness (clips, cable ties, grommets), with sizes
proposed from the bundle.

## Requirements met

HR-70, HR-71.

## How EPLAN and Capital do it, and what dcad chooses

Both put coverings on bundle segments with start and end offsets and choose sizes from the bundle diameter; fixings are
components on the bundle. dcad does the same on its 2D topology; a covering is part of a segment (exists in the model).

## Behaviour

**PR-01 Add protection.** Select segments ▸ *Add protection* ▸ kind (tape, conduit, braided sleeve, heat-shrink) ▸ part,
proposed: the smallest part of that kind whose size range holds the bundle diameter (conduit inner diameter ≥ bundle; sleeve
range; heat-shrink before / after shrinking). Tape takes a coverage (*50 % overlap*, *spiral*, *spot*).

**PR-02 Offsets.** A protection covers its whole segment unless start and end offsets are typed (from node A, from node B).
*Conduit on S4 (950 mm), 50 mm short of the connector at each end.*

**PR-03 Over several segments.** Selected segments in a row take one protection each, shown as one band; the BOM sums the
lengths per part.

**PR-04 Too small.** When the bundle grows past the protection's range (a wire added), the protection is marked (a check)
and *Resize* proposes the next part.

**PR-05 Fixings.** A node's part: clip, cable tie, grommet (and a gland at an entry node, CB-06). *Add clip* on a segment
splits it at the click (TP-04) and puts the clip there.

## Screens

Segment contextual tab *Add protection*; protection Properties (kind, part, coverage, offsets); bands on the canvas.

## Data and commands

| Command | Core | Change |
|---|---|---|
| `PROTECT`, (Properties) | `AddProtection`, `UpdateProtection`, `RemoveProtection` | MC-29 |
| `CLIP` | `SplitSegment` + node part | MC-29 |

Proposals: MC-42.

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| PR-01 | bundle Ø 9.4, conduits NW 7, 10, 13 | add conduit | NW 10 proposed |
| PR-02 | segment 950, offsets 50 / 50 | (BOM) | 850 mm of that conduit |
| PR-04 | NW 10 on a bundle growing to Ø 10.6 | add a wire | the protection is marked; *Resize* proposes NW 13 |

## Open questions

None.
