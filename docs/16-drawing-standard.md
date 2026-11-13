# 16 — Drawing standards (Symbols, Sheets & Title Blocks)

This standard specifies the graphical, geometrical and organizational rules for electrical schematics and shop drawings in dcad. It aligns with IEC 60617 (symbols), IEC 61082-1 (preparation of documents used in electrotechnology), ISO 5457 (drawing sheet sizes and layout), and ISO 7200 (title blocks).

---

## 1. Symbol drawing standard

Every symbol of the bundled library follows these rules (SY-01); the generated symbols do too. They follow
IEC 60617 in spirit: the drawings are the project's own, CC-BY-SA 4.0 with the rest of [`library/`](../library).

### Geometry

- Units are millimetres, Y up. Pins are drawn on a **5 mm pitch**; every connection point lies on the **2.5 mm grid**
  when the insertion point does.
- The **insertion point** is the first pin, at the symbol's origin.
- Bodies are drawn with 0.35 mm lines (VS-03). Pins are **stubs**, 2.5 mm long and perpendicular to the body edge, ending
  in the connection point. A stub is part of the drawing; a pin's `outward` direction is the way the stub leaves the body.
- Typical body sizes:

| Symbol | Body |
|---|---|
| Two-pin passive (resistor, capacitor, fuse) | 10 × 5 mm |
| Relay coil | 10 × 5 mm |
| Contact | 5 × 10 mm, top to bottom, drawn at rest |
| Lamp | ⌀ 7.5 mm |
| Alternator (charging generator) | 15 × 15 mm box (integrated regulator) with a ⌀ 10 mm G~ circle; B+ top, B- bottom, IG/S/LIN left, D+/W/DF right (MD-13) |
| Starter motor | ⌀ 12.5 mm motor with integrated solenoid |
| MOSFET (N-channel / P-channel) | 10 × 10 mm |
| BJT Transistor (NPN / PNP) | 10 × 10 mm |
| Zener diode | 10 × 5 mm |
| Temperature sensor (thermistor NTC) | 10 × 5 mm with temperature flag ($\vartheta$) |
| Pressure sensor | 10 × 7.5 mm with pressure arrow ($P$) |
| Hall / Speed sensor | 10 × 10 mm with Hall probe symbol |
| Potentiometer | 10 × 7.5 mm with wiper arrow |
| Emergency stop (E-stop) | 10 × 10 mm latching mushroom push-button |
| ECU or controller box | generated: n × 5 mm high |

### Pin ids and optional pins (ADR 0020, MD-12, MD-13)

- A symbol pin id names a **function**, in DIN 72552 where it has one (`B+`, `B-`, `D+`, `DF`, `W`, `30`, `31`, `50`,
  `45`, `85`, `86`, `87`), else a short function name (`IG`, `S`, `LIN`). The part's pins keep the maker's names (`B`,
  `L`, `FR`); the part's map translates, and the drawing shows the part's pin names.
- A pin may be **optional** (`"optional": true`): a part that has no such pin leaves it out of its map, and the pin,
  its stub and its label are not drawn. Every graphic that belongs to one pin (its stub, its label) carries
  `"pin": "<id>"` so that it goes with the pin. At least one pin is required.
- **Pins never move**, whatever is hidden: positions are fixed so that wires keep their place across part changes.
- **Layout rule** for a symbol with optional pins: supply on top, ground at the bottom, control and signal pins spread
  over both sides; an optional pin is never the only pin on a side.
- A new symbol is made for a different picture or pin layout, **never for a different pin count**. Two symbols for one
  kind of device (an alternator with all pins, one with two) use the same pin ids.

### Texts

- The tag goes at the upper left outside the body (anchor `label.tag`).
- Pin numbers go next to each stub, inside the stub length, 2.0 mm high; pin names inside a box, 2.0 mm high.
- No fixed device text is drawn into a symbol: a tag or part number comes from the device (REP-06).

### Adding a symbol

Add `library/symbols/<namespace>/<id>.json` ([05-file-format.md](05-file-format.md) section 7). `LibrarySymbolsTests`
checks the rules above for every symbol of the library. A part draws it through `symbolMaps`, naming every pin of the symbol that is not optional.

---

## 2. Drawing sheet & frame standard (IEC 61082-1 / ISO 5457)

Professional electrical schematics require strict page framing to support filing, binding, and clear cross-referencing.

### Paper sizes and orientation

| Paper | Dimensions (mm) | Orientation | Zone columns × rows | Drawing area (mm) |
|---|---|---|---|---|
| A3 | 420 × 297 | Landscape (default) | 10 columns × 6 rows | 390 × 277 |
| A4 | 297 × 210 | Landscape | 8 columns × 5 rows | 267 × 190 |
| A4 | 210 × 297 | Portrait | 6 columns × 8 rows | 180 × 277 |
| A2 | 594 × 420 | Landscape | 12 columns × 8 rows | 564 × 400 |

### Margins and borders

- **Filing/Binding margin (Lề đóng tập / gáy hồ sơ):** Left margin is **20 mm** (or 10 mm compact). This ensures punched holes or ring binders never obscure drawing content.
- **Outer margins:** Top, right, and bottom margins are **5 mm**.
- **Outer border (Khung viền ngoài):** Drawn at the margin boundary with line width **0.50 mm**.
- **Zone header strip (Dải tọa độ vùng):** A **5 mm** wide border strip running along the outer border.
- **Inner border (Khung viền trong):** Separates the zone header strip from the active drawing area; line width **0.35 mm**.
- **Interior Drawing Area (Vùng vẽ sơ đồ):** Strictly bounded inside the inner border.
  > [!IMPORTANT]
  > In ECAD / IEC 61082, zone dividers are **tick marks** (2.5–5 mm long within the zone strip) at coordinate boundaries. Solid grid lines must **never** cut across the active drawing area. The interior canvas remains clean for symbols and wires, with only an optional subtle snap grid.

### Zone coordinate system (Reference Grid)

- **Columns:** Numbered `1, 2, 3, …` from left to right, displayed centered in the top and bottom zone strips. Font size 2.5 mm, centered alignment.
- **Rows:** Lettered `A, B, C, …` from top to bottom (IEC/EPLAN default), displayed centered in the left and right zone strips. Font size 2.5 mm.
- **Cross-reference usage:** Combined notation e.g. `/2.3B` (Sheet 2, Column 3, Row B) identifies off-sheet wire destinations and multi-part devices.

---

## 3. Title block standard (ISO 7200 / EPLAN style)

Every formal schematic sheet features an ISO 7200-compliant title block positioned in the **bottom-right corner** of the inner drawing border.

### Title block dimensions

- **Standard full title block (A3, A2):** 180 mm wide × 40 mm high.
- **Compact title block (A4):** 120 mm wide × 30 mm high (or 180 × 30 mm).

### Cell grid layout and structure (Full 180 × 40 mm)

The 180 × 40 mm title block is organized into three major columns:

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

### Typography and line weights

- **Outer border of title block:** 0.50 mm.
- **Primary section dividers:** 0.35 mm.
- **Secondary cell grid dividers:** 0.25 mm.
- **Cell captions (Labels):** 1.6–1.8 mm, uppercase, muted grey/secondary color (`#7F8C8D`), top-left aligned inside each cell (e.g. `PROJECT`, `TITLE`, `DRAWN BY`, `SHEET`).
- **Cell values (Dynamic variables):** 2.5–3.5 mm, primary text color, bold for Title and Project Name, left or center aligned with auto-shrink on overflow.

### Variable management hierarchy

Title block fields are populated through a structured 3-tier hierarchy:

1. **Project-level metadata (Cấp dự án):**
   - Configured in `ProjectPropertiesDialog`.
   - Populates `{Project.Name}`, `{Project.Number}`, `{Company}`, `{Customer}`, `{Vehicle}`, project custom fields `{Project.Custom.*}`.
   - Updates propagate automatically to all sheets in the project.
2. **Sheet-level metadata (Cấp trang):**
   - Configured in `PagePropertiesDialog` (Title Block tab) or inline via `PropertiesPane`.
   - Populates `{Sheet.Title}` / `{Sheet.Description}`, `{Sheet.DrawnBy}`, `{Sheet.CheckedBy}`, `{Sheet.Date}`, sheet custom fields.
3. **Computed / System variables (Cấp hệ thống):**
   - Derived automatically at render/print time.
   - Populates `{Sheet.Number}`, `{Sheet.Count}`, `{Date}`, `{Rev.Index}`, `{Rev.Date}`.

