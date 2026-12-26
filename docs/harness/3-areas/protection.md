# Area: protection

Layer 3 of the harness design ([README](../README.md)). Status: **approved at G3, 2026-12-25** (D-H78); changed 2026-12-26 (D-H97). Model: `Segment.Protections`, `TopologyNode.PartId` ([domain-model.md](../2-design/domain-model.md) §4).

## Purpose

Cover segments (tape, conduit, braided sleeve, heat-shrink) and fix the harness (clips, cable ties, grommets), with sizes
proposed from the bundle.

## Requirements met

HR-70, HR-71, HR-134, HR-158, HR-159, HR-162, HR-164, HR-180.

## How EPLAN and Capital do it, and what dcad chooses

Both put coverings on bundle segments with start and end offsets and choose sizes from the bundle diameter; fixings are
components on the bundle. dcad does the same on its 2D topology; a covering is part of a segment (exists in the model).

## Behaviour

**PR-01 Add protection.** Select segments ▸ *Add protection* ▸ kind (tape, conduit, braided sleeve, heat-shrink) ▸ part,
proposed: the smallest part of that kind whose size range holds the bundle diameter (conduit inner diameter ≥ bundle; sleeve
range; heat-shrink before / after shrinking). Tape takes a coverage (*50 % overlap*, *spiral*, *spot*).

**PR-07 Kinds are data** (D-H97). Tape, conduit, braided sleeve, heat-shrink, clip, tie, grommet, label are product groups of the library. A group a company adds under `harness/protection` or `harness/fixing` - *Spiral
wrap*, with its picture and how it is counted - is in the tray, in *Show* and in the bill of materials at once.

**PR-01a With the tool, one or all.** In the Harness Studio *Protect* is picked with its kind (conduit, braid, shrink, tape): a
click on a bundle puts it on, the same click again takes it off, a drag over several bundles does them in one step; *Whole
harness* (or *The n still bare*) puts it on every bundle that has none, *Take off all n* takes that kind off everywhere (D-H69),
each sized from its own bundle - as Zuken E3.formboard adds protection and tape from the segment diameter. Until the engineer
fixes a part, the size follows the bundle; a fixed size that becomes too small is PR-04. The BOM gives conduit and sleeve
in metres and tape from the bundle's circumference and the overlap.

**PR-02 Offsets.** A protection covers its segment and stops 30 mm short of a connector or a ring by itself (D-H61); its ends are
dragged on the selected bundle, or typed (from node A, from node B).
*Conduit on S4 (950 mm), 50 mm short of the connector at each end.*

**PR-03 Over several segments.** Selected segments in a row take one protection each, shown as one band; the BOM sums the
lengths per part.

**PR-04 Too small.** When the bundle grows past the protection's range (a wire added), the protection is marked (a check)
and *Resize* proposes the next part.

**PR-05 Fixings.** Items on a segment: clip, cable tie, grommet, at so many mm from its end, dropped with their tool and slid by a drag;
they do not split the segment (D-H65). A gland is the part of an entry node (CB-06).

**PR-06 As things of their own** (D-H69). A click on a protection's name on the drawing (*NW 17*), on a clip, a grommet or a label
selects it; Shift adds more; a row of the harness list (*Conduit · 11 bundles · 5.32 m*) selects all of that kind. *Del*, the bar
beside the selection, the right button and the right panel work on everything selected, in one undo step: another kind, the size
(from the bundle, or fixed), where it starts and stops, take off. *Del* on a selected protection never removes the bundle; *Del*
on a selected bundle does. From a bundle, *Protection…* offers this bundle, all with the same protection, or the whole harness.
A bundle without a protection is not something to do: the engineer decides.

## Screens

*Protect* and *Attach* tools, the rows *On the bundles* of the harness list, the settings in the right panel and the Properties window (PR-06);
bands on the canvas.

## Data and commands

| Command | Core | Change |
|---|---|---|
| `PROTECT`, (Properties) | `AddProtection`, `UpdateProtection`, `RemoveProtection` | MC-29 |
| `CLIP`, `GROMMET`, `LABEL` | `PutOnSegment`, `SlideOnHarness`, `TakeOffSegment` (many at once) | MC-02a, MC-29 |

Proposals: MC-42.

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| PR-01 | bundle Ø 9.4, conduits NW 7, 10, 13 | add conduit | NW 10 proposed |
| PR-02 | segment 950, offsets 50 / 50 | (BOM) | 850 mm of that conduit |
| PR-06 | conduit on 11 bundles in one step | the row *Conduit*, Del | no conduit, 11 bundles, one undo step |
| PR-07 | a group *Spiral wrap* in a user's library | open the tray | it is there; put on, sized, counted in metres |
| PR-04 | NW 10 on a bundle growing to Ø 10.6 | add a wire | the protection is marked; *Resize* proposes NW 13 |

## Open questions

None.
