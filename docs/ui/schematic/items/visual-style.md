> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **U3.1** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md); old IDs (LY-, WS-, PN-, CMD-) are mapped in [README.md §5](../../README.md#5-id-scheme-and-old-ids).

# 15 — Visual style: colours, line weights, fonts, sizes, themes

One style table drives the renderer, the PDF exporter (M6) and the symbol library, so screen and print match.
It lives in `Dcad.Canvas` (`DrawingStyle`), with a light and a dark variant; print always uses the light one.

---

### VS-01 Style table
| Element | Line width | Colour (light) | Colour (dark) |
|---|---|---|---|
| Frame border | 0.5 mm | black | #D0D0D0 |
| Zone dividers, title block lines | 0.25 mm | black | #A0A0A0 |
| Symbol body | 0.35 mm | black | #E6E6E6 |
| Pin stub | 0.35 mm | black | #E6E6E6 |
| Wire | 0.35 mm | #1F3A93 (dark blue) | #7FA7FF |
| Wire, "show colours" | 0.5 mm | wire colour | wire colour |
| Selection | +0.3 mm halo | #0078D4 | #4CC2FF |
| Hover | +0.2 mm halo | #0078D4 at 40 % | #4CC2FF at 40 % |
| Off-sheet arrow | 0.35 mm | black | #E6E6E6 |
| Unconnected pin marker | 0.25 mm circle | #D13438 | #FF6B6B |
| Grid dots | 1 px | #C8C8C8 | #3A3A3A |

**Layer.** Canvas. **Core.** none. **Check.** The owner approves a sample sheet in both themes.

### VS-02 Fonts
**Behaviour.** One open-licensed font family for drawings (e.g. **Inter** or **Noto Sans**, OFL) with full
Vietnamese coverage, embedded in the app and in PDFs; a monospace (e.g. **JetBrains Mono**/**Noto Sans
Mono**, OFL) for the command line.
**Layer.** App/Canvas resources. **Core.** none. **License.** OFL is acceptable for fonts (record it in
the license notice; it is not a code dependency).

### VS-03 Line widths scale with zoom
**Behaviour.** Line widths are in mm (true scale) with a minimum of 1 px on screen; UI adorners (grips, snap
marker, selection halo minimum) are in screen px.
**Layer.** Canvas.Avalonia. **Core.** none.

### VS-04 Text sizes
| Text | Height |
|---|---|
| Device tag | 3.0 mm |
| Pin number | 2.0 mm |
| Pin name (inside box) | 2.0 mm |
| Wire number | 2.0 mm |
| Cross-reference | 2.0 mm |
| Notes (default) | 2.5 mm |
| Title block values | 2.5–5 mm per cell |

### VS-05 Grips and snap markers
Segment grip: 6 px square, filled white with a blue border; end grip: 7 px circle; snap marker kinds as in
CV-05; all scale with Windows DPI.

### VS-06 Selection rectangle
Window: blue border, light blue fill 15 %; crossing: green dashed border, light green fill 15 %.

### VS-07 Ghost (drag/placement preview)
Item drawn at 50 % opacity in the selection colour; re-routed wires during drag drawn dashed.

### VS-08 Dark theme
Paper dark grey #1E1E1E, outside #121212, contents as in VS-01 dark column; printing/PDF always light.

### VS-09 Icons
See WS-03.

### VS-10 Level-of-detail thresholds
Texts hidden below 4 px height; symbol details below a 6 px body → outline only; pin markers hidden below
1 px/mm; grips hidden below 3 px segment length; wire numbers hidden below 3 px. Print applies none of these.
