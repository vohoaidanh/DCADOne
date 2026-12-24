# Area: harness drawing

Layer 3 of the harness design ([README](../README.md)). Status: **draft 2026-12-23 written ahead of G2 at the owner's
request; waits for G3.** Model: [domain-model.md](../2-design/domain-model.md) §11 (`Sheet.Placements`).

## Purpose

The shop's main print: one harness on an A3 (or A4) plot frame, its topology with lengths written as dimensions (not to
scale, D-H05), connector callouts, protections, splices, the BOM and notes, the title block with part number and revision.

## Requirements met

HR-100, HR-105 (fields on the drawing); HR-108 (tiled printing) is later.

## How EPLAN and Capital do it, and what dcad chooses

Capital makes formboard drawings from the harness design with tables placed on them and kept live; EPLAN Harness proD
derives the nailboard from 3D. dcad makes the drawing from data each time; only where things sit is stored, so the drawing
can never disagree with the harness.

## Behaviour

*In the Harness Studio (S6):* *Sheet* (P) shows the harness on A3 from the data: the drawing as on the page (bundles, lengths,
connector tables, protections), the bill of materials, notes, the revision table, the title block; a sheet with lengths not
typed, parts not chosen or errors carries NOT FOR PRODUCTION with the reasons. Print / PDF from the same view.

**HD-01 New harness drawing.** On a harness ▸ *New harness drawing*: a page of kind `Formboard` naming the harness, with the
project's harness plot frame (A3 landscape by default, `NewProjectDefaults`), and first placements: the topology filling the
drawing area, the BOM at the bottom right, a notes area. A harness may have several such pages (charts on the next).

**HD-02 The topology view.** Drawn from the topology's node positions, scaled to fit its placement (or a typed scale), never
from lengths. Each segment shows its length as a dimension text (`800`, with tolerance if any); connector ends show a callout:
tag, housing part number, and the device; splices a dot with tag; protections a band with kind and part; clips and grommets
their symbol; entry nodes the cabinet tag; the view side of each connector is on its chart, not here.

**HD-03 Tables.** *Place table* ▸ BOM, connector chart (one end or all), splice list, wire list, cut list, notes legend: each a
placement whose content is the report's rows for this harness (outputs area). Drag to move; corner to change the scale of the
text within limits. A table that does not fit its page says so in red and can be moved to another page of the harness.

**HD-04 Title block.** The harness's tag, name, part number and revision are frame fields (`{harness.tag}`,
`{harness.partNumber}`, `{harness.revision}`) through `FrameFields` (CR-46), filled from the page's harness.

**HD-05 Following the data.** Any edit redraws what it touches: a new wire changes the BOM and a callout; a length changes its
dimension. Nothing is stored that could be stale; a placement whose harness no longer has its subject (a chart of a removed
end) is shown empty with its name.

**HD-06 Printing.** Through the existing PDF and print (`PdfExporter`, Output tab), the plot frame's paper; the drawing is
light as every print (`DrawingStyle`).

## Screens

The Formboard page in the page editor with its placements (move, scale, delete), *Place table* menu, harness fields in the title
block editor's field list.

## Data and commands

| Command | Core | Change |
|---|---|---|
| `HARNESSDRAWING <harness>` | `AddSheet` (kind `Formboard`) + placements | MC-12 |
| `PLACETABLE <report>` | `SetPlacements` | MC-12 |

Painters: Canvas `Rendering/Harness` (topology view, dimensions, callouts), tables drawn like the generated pages (F6). Rows:
Engine `Reports` (MC-44).

## Tests

| Item | Given | When | Then |
|---|---|---|---|
| HD-01 | W3 with a topology | new harness drawing | a `Formboard` page with topology, BOM and notes placed; title block shows W3's part number |
| HD-02 | segment of 800 drawn 3 cm long | (draw) | the dimension reads 800 |
| HD-05 | the drawing open | add a wire to W3 | BOM count and callout update; no other step |
| HD-06 | the page | export PDF | one A3 page, light |

## Open questions

None.
