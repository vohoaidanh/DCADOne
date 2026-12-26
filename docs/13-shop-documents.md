# 13 — Shop Floor Documents (printouts for harness workers)

> **Replaced by [docs/harness/3-areas/outputs.md](harness/3-areas/outputs.md) and [harness-drawing.md](harness/3-areas/harness-drawing.md) (2026-12-26, D-H03, D-H100).** Kept as a source; nothing here is to be built.

Principle: **each manufacturing station gets the document for its job**, not one overloaded drawing.

| Station | Document | Format |
|---|---|---|
| 1. Cut, strip, crimp | **Cut list** sorted by wire type → CSA → color | PDF/Excel + CSV for cutting machines |
| 2. Splices | **Splice sheet**: splice id, wires, position from nearest connector | PDF |
| 3. Lay-up on board | **Formboard** (1:1 or dimensioned) | PDF (plotter or tiled) |
| 4. Insert terminals | **Connector charts**: face view + cavity table | PDF |
| 5. Taping, conduit, clips | Annotations on formboard | PDF |
| 6. Continuity test | **Test table** (from-to per net) | PDF/CSV |
| 7. Labelling | **Wire markers & harness labels** | CSV/PDF for label printers |

## 1. Formboard drawing

Contents:
- Bundles drawn as **double lines, width proportional to bundle diameter**.
- **Segment dimensions** between nodes, with tolerance (project default ±10 mm, per segment override).
- Nodes: branch points, board fixtures (nails/forks), clips (with part number), grommets.
- At each connector end a **callout**: tag, housing P/N, **face view** with cavity numbers, per cavity
  wire number + color swatch + color code + CSA, terminal and seal P/N, empty cavities and cavity plugs.
- **View direction always printed** ("viewed from wire side" / "from mating side") — most common shop error.
- Protections on segments (type, size, start/end).
- Splices, ground eyelets, label positions.
- BOM, notes, revision table, title block.

Print modes:
- **1:1** on large-format plotter, or **tiled** onto A3/A4 sheets with overlap and registration marks
  (small shops without plotters).
- **Not to scale, dimensioned** on one A3 sheet.

## 2. Connector chart

```
┌─ A10.X1 · Engine ECU · TE 1-967616-1 (48 cav.) · Viewed from wire side ───────────────┐
│ ┌────────────────────────────┐  Cav │ Wire │ Color │ mm² │ Terminal │ Seal │ To       │
│ │ ○1  ●2  ●3  ○4  ●5 … ●12  │    2 │ 2041 │ RD/WH │ 0.5 │ …        │ …    │ F12:2    │
│ │ ●13 ●14 ○15 …             │    3 │ 2042 │ BK    │ 0.5 │ …        │ …    │ GP101    │
│ └────────────────────────────┘  ○ empty – plug P/N …                                  │
└───────────────────────────────────────────────────────────────────────────────────────┘
```
If the housing has no face geometry, a simple grid is drawn from the cavity count.

## 3. Cut list

| # | Wire | Type | mm² | Color | Cut length | Strip A/B | Terminal A | Terminal B | Seal A/B |
|---|---|---|---|---|---|---|---|---|---|

CSV columns are configurable (column mapping presets per machine brand, later).

## 4. Readability rules

- Color always printed with **text code** (black-and-white printers).
- **Print language independent of UI language** (e.g. English UI, Vietnamese shop documents).
- Large fonts, bold lines, max information density per sheet configurable.
- Every document shows harness tag, revision, date, page x/y.

## 5. Data required (see 04-domain-model.md)

Housing face outline + cavity positions + view direction, cavity plug part, terminal strip length,
segment tolerance, protection offsets, fixing part on nodes, wire marker text, print settings
(language, tiling, paper).
