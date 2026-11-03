# 16 — Symbol drawing standard

Every symbol of the bundled library follows these rules (SY-01); the generated symbols do too. They follow
IEC 60617 in spirit: the drawings are the project's own, CC-BY-SA 4.0 with the rest of [`library/`](../library).

## Geometry

- Units are millimetres, Y up. Pins are drawn on a **5 mm pitch**; every connection point lies on the **2.5 mm grid**
  when the insertion point does.
- The **insertion point** is the first pin, at the symbol's origin.
- Bodies are drawn with 0.35 mm lines (VS-03). Pins are **stubs**, 2.5 mm long and perpendicular to the body edge, ending
  in the connection point. A stub is part of the drawing; a pin's `outward` direction is the way the stub leaves the body.
- Typical body sizes:

| Symbol | Body |
|---|---|
| Two-pin passive | 10 × 5 mm |
| Relay coil | 10 × 5 mm |
| Contact | 5 × 10 mm, top to bottom, drawn at rest |
| Lamp | ⌀ 7.5 mm |
| ECU or controller box | generated: n × 5 mm high |

## Texts

- The tag goes at the upper left outside the body (anchor `label.tag`).
- Pin numbers go next to each stub, inside the stub length, 2.0 mm high; pin names inside a box, 2.0 mm high.
- No fixed device text is drawn into a symbol: a tag or part number comes from the device (REP-06).

## Adding a symbol

Add `library/symbols/<namespace>/<id>.json` ([05-file-format.md](05-file-format.md) section 7). `LibrarySymbolsTests`
checks the rules above for every symbol of the library. A part draws it through `symbolMaps`, naming every pin of the symbol.
