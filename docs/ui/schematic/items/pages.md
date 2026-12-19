> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.7** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 03 — Pages (sheets): create, types, numbering, navigator, page properties

Current state (M5): `NEWSHEET` adds sheet *n+1* on A3 landscape; sheets have a number, title and
template; the Project panel lists them; double-click opens them; Ctrl+PgDn/PgUp step through them.

Terms: we say **page** in the UI (EPLAN "page", QElectroTech "folio") and keep `Sheet` in code.

---

### PG-01 New page dialog
**Behaviour.** Page ▸ New page… (Ctrl+T) opens:
- **Page number:** suggested next free number, editable. A duplicate is refused inline.
- **Page type:** Schematic (default) / Overview / Graphic / Cover / Contents (PG-02).
- **Description:** e.g. "Headlamps"; multi-line allowed; shown in the navigator and in the title block.
- **Template:** list of templates with a thumbnail (A3 landscape, A4 landscape, A4 portrait, …, TB-01).
- **Insert position:** at the end (default) / after the current page / before the current page; the
  pages after it are renumbered (asks first).
- Buttons: **Create** (create and open), **Create & next** (create, keep the dialog open with the next
  number — like EPLAN [Apply]), **Cancel**.

Pre-filled from the currently selected page (type, template), like EPLAN.
**Ref.** E (New page dialog, [Apply] creates several pages). **Layer.** App.
**Core.** ADR for description/type (PG-02, PG-03); renumbering uses the existing `ReorderSheets`.
**Tests.** View model: suggestions, duplicate number, insert-after renumbering as one transaction.
**Check.** Create 3 pages with "Create & next", then insert a page after page 1.

### PG-02 Page types
**Behaviour.**
| Type | Content | Notes |
|---|---|---|
| Schematic | symbols, wires, texts | the only type with wiring tools |
| Overview | block-level symbols, texts | no electrical meaning (DRC ignores it) |
| Graphic | shapes, images, texts | e.g. connector views, notes |
| Cover | generated from project data + template | read-only content, title block |
| Contents | generated list of pages | regenerated on demand |

Tools not allowed on a type are greyed (the wire tool on Graphic).
**Ref.** E (interactive and automatic page types). **Layer.** App/Canvas. **Core.** ADR (`Sheet.Kind`).
**Check.** On a Graphic page, the Wire button is disabled.

### PG-03 Page description and title
**Behaviour.** Each page has a *description* (free text, multi-line). It shows in the tab (`2 · Lighting`),
the navigator, the title block and cross-reference tooltips. The existing `Title` becomes the description
(migration: Title → Description).
**Ref.** E (page description). **Layer.** App. **Core.** ADR (with PG-02).
**Check.** Edit the description in page properties; the tab and navigator update at once.

### PG-04 Page properties dialog
**Behaviour.** Page ▸ Page properties… (Ctrl+L, or right-click a tab/page) has these tabs:
- *General:* number, type, description, template (change = TB-12 behaviour), grid size, orientation
  (read-only, from the template).
- *Title block:* the page's own title-block values (drawn by, checked by, date, page revision, custom
  fields), shown with the value the variable resolves to.
- *Defaults:* default wire CSA/colour for wires drawn on this page (Q "folio conductor type").
- *Info:* created, last modified, last editor (read-only, like EPLAN).

**Ref.** E (page properties), Q (folio properties). **Layer.** App. **Core.** Ext for the per-page
defaults (`Sheet.Ext["dcad.ui.wireDefaults"]`), ADR fields as above.
**Tests.** View model. **Check.** Change the page wire default to 1.5 mm²; a new wire on that page gets 1.5.

### PG-05 Page navigator (tree)
**Behaviour.** A panel (replaces the "Sheets" list of the Project panel) with:
- a tree view grouped by type: *Pages* ▸ `1 Cover`, `2 Power supply`, … and a flat list mode;
- columns in list mode: number, description, type, template, modified;
- a filter box (number or description);
- double-click opens; single click selects (the Properties panel shows the page);
- multi-select for delete or print (later);
- drag to reorder (renumbers on drop, asks first);
- a context menu: Open, New page before/after, Duplicate, Delete, Page properties…, Renumber….

**Ref.** E (page navigator tree/list), Q (projects panel). **Layer.** App. **Core.** none
(`ReorderSheets` exists).
**Tests.** View model: reorder by drag produces one command; the filter works.
**Check.** Drag page 3 above page 2; numbers update; undo restores them.

### PG-06 Open, activate and close pages
**Behaviour.** Opening an already open page activates its tab. Closing a tab does not delete the page.
The last active page per project is remembered (`AppSettings`) and reopened with the project.
**Layer.** App. **Core.** none. **Check.** Reopen the project: the same page is shown.

### PG-07 Duplicate page
**Behaviour.** Duplicate copies a page with its symbols, texts, shapes and wire drawings. Devices: ask
*Keep the same devices* (the copy shows the same devices again, as a second view) or *Create new
devices* (new tags by the tag suggester, and new wires between the copies). Default: new devices.
**Ref.** both. **Layer.** App. **Core.** none (composition of existing commands in one transaction).
**Tests.** Transaction content and the uniqueness of new tags. **Check.** Duplicate the headlamp page
with new devices: E3/E4 appear, DRC is clean.

### PG-08 Delete page
**Behaviour.** Delete asks: *Delete only the drawings* (devices stay; they become "not placed" and DRC
DATA002 reports them) or *Delete the drawings and the devices only shown here*. One undo step.
**Layer.** App. **Core.** none (`DeleteSheet`, `DeleteDevice` exist).
**Check.** Delete a page, undo: everything is back.

### PG-09 Renumber pages
**Behaviour.** Page ▸ Renumber pages… with: start number, step, the order (navigator order), and a
preview of old → new. Cross-references update because they are derived.
**Layer.** App. **Core.** none. **Check.** Renumber 1..5 to 10, 20, …: the off-sheet texts follow.

### PG-10 Go to page
**Behaviour.** Ctrl+G opens a quick box (type a number or part of a description, Enter opens it).
**Layer.** App. **Core.** none. **Check.** Ctrl+G, type "light", Enter.

### PG-11 Page thumbnails (later)
**Behaviour.** The navigator can show small thumbnails (rendered from the scene, cached per snapshot).
**Layer.** App/Canvas. **Core.** none. **Priority.** P6.

### PG-12 Sub-pages (later)
**Behaviour.** Page numbers like `3.a`, `3.b` (EPLAN sub-pages) for inserting without renumbering.
**Core.** ADR (number becomes a string). **Priority.** After M5b; recorded here so the number field is not
designed as int-only in the UI.

### PG-13 Page coordinates and zones in the tooltip
**Behaviour.** Hovering a symbol shows `K1 · page 2 · zone 3B` (zone from the template grid).
**Layer.** Canvas/App. **Core.** none.

### PG-14 Cover page generator
**Behaviour.** A Cover page renders project data (name, number, customer, vehicle, company logo, revision
table) in a layout defined by the template (TB-10). Read-only; refreshes automatically.
**Layer.** Canvas (derived render items). **Core.** ADR for `Sheet.Kind` only.
**Check.** Change the customer; the cover updates.

### PG-15 Contents page generator
**Behaviour.** A Contents page lists the pages: number, description, type, last modified. It flows over
several Contents pages if long. It is derived on render, never stored.
**Layer.** Canvas. **Core.** none beyond PG-02. **Check.** Add a page; the contents list grows.

**Device list page** (SR-PAGE-13, built 2026-12-19): the same, for the project's devices - tag, description, value, part number, maker,
location, pages - in the order and with the texts of the device list report. `NEWDEVICELIST`.

### PG-16 Page count variables
**Behaviour.** `{Sheet.Number}`, `{Sheet.Count}`, `{Sheet.Description}`, `{Sheet.Type}`,
`{Sheet.Modified}` are available to title blocks (TB-06).
**Layer.** Canvas (variable resolver). **Core.** none.

### PG-17 Page order in the tab bar vs the navigator
**Behaviour.** The tab order is free (user-dragged); the navigator always shows page-number order.
Ctrl+PgDn follows page-number order (as today). Ctrl+Tab follows tab order.
**Layer.** App. **Core.** none.

### PG-18 Empty-page hint
**Behaviour.** A new empty schematic page shows a faint centered hint: "Drag a device here from the
Devices navigator, or press PD" (disappears with the first item).
**Layer.** App. **Core.** none.
