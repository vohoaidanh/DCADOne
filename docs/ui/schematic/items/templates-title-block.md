> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.7** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 04 — Templates: paper, frame, zones, title block, variables, revisions

> **CR-35 (2026-11-24):** this thing is now called a **plot frame** (EPLAN's word); "template" is no longer used for it. A plot
> frame = page format (paper, margins, reference grid) + title blocks (library items of their own) + drawn elements (line,
> polyline, rectangle, circle, arc, text with `{expressions}`, image), designed in an editor like EPLAN's. The cell / table block
> model of CR-34 T1 is replaced; TB-04 reads "title block = drawn elements", TB-11 (editor) is no longer deferred. See
> [decisions.md CR-35](../../decisions.md). Below, "template" is the old wording.
>
> **CR-36 (built 2026-12-19):** how frames and title blocks are used, made, designed and updated is in
> [decisions.md CR-36](../../decisions.md): the *Plot frame* dialog, *New plot frame* in three steps, the editors with their ribbon tab and
> title block gallery, one-hop updates from a title block to the library's frames and from the library to the project.

Current state (M5): `PlotFrame` has id, paper, orientation, width/height, zone columns/rows and a list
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
definitions live with `PlotFrameDefaults`.
**Check.** Create one page per template; each prints its frame and title block.

### TB-02 Frame geometry
**Behaviour.** The frame conforms to IEC 61082-1 and ISO 5457:
- Outer trim line: paper edge (not printed).
- Margins: Left margin is **20 mm** (for filing, hole punching, or ring binding); top, right, and bottom margins are **5 mm**.
- Outer border: drawn along the margin perimeter with line width **0.50 mm**.
- Zone coordinate strip: a **5 mm** wide strip between the outer border and the inner border.
- Inner border: line width **0.35 mm**, enclosing the active drawing canvas.
- Zone dividers: **Tick marks only** (2.5 mm or 5 mm long inside the zone strip) at coordinate boundaries.
  > [!IMPORTANT]
  > Coordinate lines must **never** cross through the interior schematic drawing area. The drawing area remains clear for schematic components and wiring.

**Ref.** both (IEC 61082 drawing sheets). **Layer.** Canvas. **Core.** ADR (margins in `PlotFrame`).
**Tests.** Snapshot image per template. **Check.** Compare the A3 frame to a printed EPLAN-style sheet.

### TB-03 Zone headers (columns and rows)
**Behaviour.**
- **Columns (1..10 or 1..8):** Numbered from left to right along both the top and bottom zone strips. Font size 2.5 mm, centered horizontally and vertically in each zone cell.
- **Rows (A..F or A..D):** Lettered from top to bottom (IEC/EPLAN default) along both the left and right zone strips. Font size 2.5 mm, centered.
- The count and sizes come from the template (`ZoneColumns`, `ZoneRows`). Zone labels are utilized by cross-references (`XR-01`) and the symbol coordinate tooltip (`PG-13`, e.g. `K1 · page 2 · zone 3B`).

**Ref.** Q (folio size), E (plot frame). **Layer.** Canvas. **Core.** ADR (header on/off flags).
**Check.** A3: columns 1–10 top and bottom, rows A–F left and right.

> **CR-46 (2026-12-19)** replaces the layout of TB-05, the fallback words of TB-06 and the fixed fields of TB-07: the standard block
> has every field ISO 7200 asks for and prints nothing for a missing value; a page's fields are the ones its frame prints
> ([decisions.md](../../decisions.md), [mockup](../page-properties.html)).
>
> **CR-52 (2026-12-20)** replaces TB-08: the revision history is a part of the standard title block, joined to its left side (on top of it on
> A4 portrait), and its rows are typed in Project properties ▸ *Revision history*; a double click on the history opens it (TB-07.1).

### TB-04 Title block cell model
**Behaviour.** A title block is a structured grid of **cells** located in the bottom-right corner of the inner drawing border:
- Each cell has a bounding rectangle, an optional caption (small uppercase muted text, e.g. `PROJECT`, `TITLE`, `DRAWN BY`, `SHEET`), dynamic content (variable expression `{...}` or static text), font size, alignment (left/center/right, top/middle/bottom), and auto-shrink to fit on text overflow.
- Cells can be merged across rows and columns.
- A logo cell displays an image (TB-09) preserving aspect ratio, or falls back to `{Company}` text if no logo image is set.
- Line widths: Title block outer border 0.50 mm, primary section dividers 0.35 mm, inner cell dividers 0.25 mm.

**Ref.** Q (title block cells, rows, columns), ISO 7200. **Layer.** Canvas (render), App (editor later TB-11).
**Core.** ADR (cells instead of only names).
**Tests.** Render the cell layout; overflow shrink. **Check.** The full title block matches the sketch in TB-05.

### TB-05 Default title block layout (full)
**Behaviour.** Standard full title block is **180 × 40 mm** (IEC 61082 / ISO 7200 / EPLAN standard), docked to the bottom-right of the inner border:
```
+---------------------------------------------------------------------------------------------------+
|<--- 40 mm (Branding/Rev) --->|<------- 85 mm (Project & Sheet Info) ------->|<-- 55 mm (Doc/Page) -->|
+------------------------------+---------------------------------------------+-------------------------+
| [Company Logo]               | Project: {Project.Name}                     | Doc No: {Project.Number}|
|                              |                                             +-------------------------+
| {Company}                    | Title:   {Sheet.Description}                | Customer: {Customer}    |
+--------------+---------------+----------------------+----------------------+-------------------------+
| Rev: {Rev.Ix}| Date: {Rev.Dt}| Drawn:   {Sheet.DrawnBy}  Date: {Date}      | Sheet:  {Sheet.Number}  |
| Status: Rel. | Type: {Sheet.Kind} | Checked: {Sheet.CheckedBy}                | of      {Sheet.Count}   |
+--------------+---------------+---------------------------------------------+ Format: A3 | Scale: 1:1 |
+---------------------------------------------------------------------------------------------------+
```
Compact (A4): 120 × 30 mm (or 180 × 30 mm) with project, description, page x/y, date, revision.
Captions: font 1.6–1.8 mm, grey (`#7F8C8D`).
Values: font 2.5–3.5 mm, primary color, bold for Title and Project Name.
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

### TB-07 Editing title block values and Sheet UX
**Behaviour.**
1. **Direct Canvas Interaction:**
   - Clicking inside the Title Block highlights the title block boundary and focuses the sheet in the **Properties Panel** (right sidebar), displaying its title-block fields (Title/Description, Drawn by, Checked by, Date, Revision, Template) for immediate inline editing.
   - Double-clicking inside the Title Block opens **Page properties ▸ Title block** tab (`PG-04`).
   - Right-clicking inside the Title Block opens a context menu with options: *Edit Page Properties...*, *Edit Project Properties...*, *Switch Template...*, *Export Sheet...*.
2. **Variable Hierarchy & Scope Separation:**
   - **Project Scope:** Company, Project Name, Project Number, Customer, Vehicle model are managed once in `ProjectPropertiesDialog` and automatically update on every page's title block across the entire project.
   - **Sheet Scope:** Title/Description, Drawn by, Checked by, Page Revision are managed per page via `PagePropertiesDialog` or `PropertiesPanel`.
   - **System Computed:** Sheet number, sheet count, and release date are automatically derived by the CAD engine.

**Layer.** App. **Core.** none (`Sheet.TitleBlock`). **Check.** Double-click the title block opens Page Properties; editing fields updates title block in real time.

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
