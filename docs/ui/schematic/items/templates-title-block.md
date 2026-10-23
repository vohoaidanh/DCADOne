> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.7** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 04 — Templates: paper, frame, zones, title block, variables, revisions

Current state (M5): `SheetTemplate` has id, paper, orientation, width/height, zone columns/rows and a list
of title-block field *names*. The renderer draws only the page border; nothing is written in the title block.

Model: a **template** describes everything printed on a page that is not schematic content: the frame,
the zone headers and the title block (EPLAN "plot frame", QElectroTech "folio size + title block").

---

### TB-01 Built-in templates
**Behaviour.** Shipped templates, chosen in New page and Page properties:
| Id | Paper | Zones (columns × rows) | Title block |
|---|---|---|---|
| `dcad/a3-landscape` | 420 × 297 | 10 × 6 (1–10 / A–F) | full, bottom right |
| `dcad/a4-landscape` | 297 × 210 | 8 × 5 | compact, bottom right |
| `dcad/a4-portrait` | 210 × 297 | 6 × 8 | compact, bottom |
| `dcad/a2-landscape` | 594 × 420 | 12 × 8 | full |
| `dcad/a3-landscape-plain` | 420 × 297 | 10 × 6 | none (graphic pages) |

**Layer.** Canvas (template rendering) and App (picker). **Core.** ADR (TB-02 model); the built-in
definitions live with `SheetTemplateDefaults`.
**Check.** Create one page per template; each prints its frame and title block.

### TB-02 Frame geometry
**Behaviour.** The frame has an outer trim line (paper edge, not printed), a drawing border with margins
(default 10 mm left for binding, 5 mm others) and an inner border at 5 mm for the zone header strip.
Line widths: border 0.5 mm, zone dividers 0.25 mm (VS-03).
**Ref.** both (IEC 61082 drawing sheets). **Layer.** Canvas. **Core.** ADR (margins in `SheetTemplate`).
**Tests.** Snapshot image per template. **Check.** Compare the A3 frame to a printed EPLAN-style sheet.

### TB-03 Zone headers (columns and rows)
**Behaviour.** Column numbers along the top and bottom strips, row letters along the left and right strips;
the count and size come from the template (Q: number/width of columns, number/height of rows, headers
on/off). Zone labels are used by cross-references (XR-01) and by the PG-13 tooltip.
**Ref.** Q (folio size), E (plot frame). **Layer.** Canvas. **Core.** ADR (header on/off flags).
**Check.** A3: columns 1–10 top and bottom, rows A–F left and right.

### TB-04 Title block cell model
**Behaviour.** A title block is a grid of **cells**: each cell has a rectangle, an optional caption (small
grey text, e.g. "Drawn"), a content (a fixed text or a variable expression), font size, alignment
(left/centre/right, top/middle/bottom), and whether the text may shrink to fit. Cells can be merged.
A logo cell shows an image (TB-09).
**Ref.** Q (title block cells, rows, columns). **Layer.** Canvas (render), App (editor later TB-11).
**Core.** ADR (cells instead of only names).
**Tests.** Render the cell layout; overflow shrink. **Check.** The full title block matches the sketch in TB-05.

### TB-05 Default title block layout (full)
**Behaviour.** 180 × 40 mm, bottom right:
```
┌──────────────┬──────────────────────────────┬───────────┬──────────────┐
│ [logo]       │ {Project.Name}                 │ Customer  │ Page         │
│ {Company}    │ {Sheet.Description}            │ {Cust.}   │ {Sheet.Number}│
├────┬─────────┼──────────────┬───────────────┼───────────┤ of {Count}   │
│Rev │{Rev.Ix} │ Drawn {Sheet.DrawnBy} {Date} │ Project no│              │
│Date│{Rev.Dt} │ Checked {Sheet.CheckedBy}    │ {Proj.No} │ Template A3  │
└────┴─────────┴──────────────┴───────────────┴───────────┴──────────────┘
```
Compact (A4): 120 × 30 mm with project, description, page x/y, date, revision.
**Ref.** both. **Layer.** Canvas. **Core.** ADR (layout data).
**Check.** Owner approves the layout from a snapshot; changes are applied before TB-06.

### TB-06 Variables and their resolution
**Behaviour.** Cell contents can mix text and variables `{…}`:
- project: `{Project.Name}`, `{Project.Number}`, `{Project.Description}`, `{Company}`, `{Customer}`,
  `{Vehicle}`, `{Author}`, `{ApprovedBy}`, `{Project.Custom.X}`;
- page: `{Sheet.Number}`, `{Sheet.Count}`, `{Sheet.Description}`, `{Sheet.Type}`, `{Sheet.DrawnBy}`,
  `{Sheet.CheckedBy}`, `{Sheet.Date}`, `{Sheet.Custom.X}`;
- revision: `{Rev.Index}`, `{Rev.Date}`, `{Rev.Description}`, `{Rev.Author}` (latest), `{Rev[n].…}`;
- dates: `{Date}` (today, at print), `{Saved}` (last save).

An unknown variable renders as `?{name}` in red on screen (never in print). The resolver is pure and lives
in Canvas, so the PDF exporter (M6) reuses it.
**Ref.** Q (QElectroTech variables, custom variables), E (plot frame properties). **Layer.** Canvas.
**Core.** none (reads existing and PR-02 fields); page-level values in `Sheet.TitleBlock` (exists).
**Tests.** Resolver unit tests for each variable, the missing-variable case and escaping `{{`.
**Check.** Fill the project and page fields; every cell shows them.

### TB-07 Editing title block values
**Behaviour.** Double-click inside the title block opens Page properties ▸ Title block (PG-04). The page
fields are edited there, the project fields in Project properties. The Properties panel shows the page's
title-block values when nothing is selected on the page.
**Layer.** App. **Core.** none (`Sheet.TitleBlock`). **Check.** Double-click the title block.

### TB-08 Revision table
**Behaviour.** An optional revision table area (template-defined, up to 5 rows) lists the latest
revisions: index, date, description, author.
**Layer.** Canvas. **Core.** none (revisions exist). **Check.** Add 2 revisions; both rows show.

### TB-09 Logo
**Behaviour.** The project's company logo (PNG/SVG, from Project properties) is stored in the project
(`ext/dcad.ui/logo.png` through the ExtFiles mechanism) and drawn in the logo cell.
**Layer.** App/Canvas. **Core.** Ext (ExtFiles).
**Check.** Pick a logo; it appears on every page and survives save/reopen.

### TB-10 Cover and contents layouts
**Behaviour.** A template may define a cover layout (large title, project fields, revision table) and a
contents layout (table area) used by PG-14/PG-15.
**Layer.** Canvas. **Core.** ADR (with TB-04).

### TB-11 Template editor (later)
**Behaviour.** A visual editor to draw cells, assign variables and save a user template into the project
or a user folder (Q title block editor). Until then, templates are JSON files (documented format).
**Priority.** After M5b; recorded so that TB-04 stays editor-friendly.

### TB-12 Changing a page's template
**Behaviour.** When a page changes to a smaller paper size, content outside the new drawing area is
reported ("3 items outside the frame") with *Move them inside* / *Keep* (EPLAN warns about this).
**Ref.** E (smaller format pushes content out). **Layer.** App. **Core.** none.
**Check.** Change A3 → A4 with content on the right edge: the warning lists it.

### TB-13 Project default template
**Behaviour.** The project setting (PR-03) chooses the template for new pages; New page pre-selects it.
**Layer.** App. **Core.** see PR-03.

### TB-14 Paper border shading
**Behaviour.** On screen, outside the paper is a darker background, the paper is white (dark theme:
dark grey paper with light lines, VS-08); the printable area is clear at any zoom.
**Layer.** Canvas.Avalonia. **Core.** none. **Check.** Zoom out: the page reads as a sheet of paper.
