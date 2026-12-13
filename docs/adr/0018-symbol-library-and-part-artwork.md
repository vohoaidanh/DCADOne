# ADR 0018 — Symbol library and open part categories

- Status: Accepted (2026-11-03; the owner left the content to the agent: "ARD 0018 sửa theo ý bạn"); amended by
  [ADR 0020](0020-part-driven-drawing-one-symbol-path.md): no `Part.Symbols`, no category defaults, `defaultFor` on the part
- Superseded in part (2026-12-13) by [ADR 0023](0023-functions-parts-and-devices-the-eplan-way.md): §Pin maps (`Part.SymbolMaps`) -
  a part maps its pins to its functions' points, and a function is drawn by its block's symbol. The symbol library stays.

## Context
Each `Part` draws its own `Symbols`, so ten relays repeat the same coil and contact drawing, and a part with no
drawing falls straight to a generated box. U3.2 needs about 25 IEC symbols shared by many parts. `PartCategory` is a
closed enum, so a plugin cannot add a category (REP-13). No version of dcad has been released, so there are no user
files to keep ([CR-04](../ui/decisions.md#4-change-requests)).

## Decision
- **Library symbols (D-34, CORE-B1).** A `LibrarySymbol` (`SymbolRef` `<namespace>/<id>`, graphics, anchors and its
  own `Pins: [{ Id, Position, Direction }]`) lives in `symbols/<namespace>/<id>.json` of a library. It knows nothing
  about parts, so one drawing serves every relay.
- **Pin maps.** `Part.SymbolMaps: [{ Role, Symbol, PinMap: { symbolPin → LocalPinRef } }]` says which part pin each
  symbol pin is. Changing to another relay changes only the map. A pin map must name every symbol pin, with pins the
  part has; a symbol pin left out is an error, not a hidden pin.
- **One drawn form.** A map plus its library symbol is turned into a plain `SymbolDef` by `SymbolResolver`.
  `SymbolInstance.SymbolId` keeps naming a role, and the Canvas, the Engine and the validator keep seeing
  `SymbolDef`; none of them knows where the drawing came from.
- **Resolution (REP-03).** The first that exists: the part's own `Part.Symbols[role]`, `Part.SymbolMaps[role]`, the
  category default, the generator. The own symbol wins so that ECUs and fuse boxes can keep a special drawing.
- **Category defaults.** `ProjectSettings.Drawing.DefaultSymbols: { category → [{ Role, Symbol }] }` have no pin map.
  The symbols' pins take the part's pins in order, role after role. A default applies only when the total pin counts
  are equal; otherwise the generator draws the part, which is always correct if plain.
- **Embedding (extends ADR 0012).** Every library symbol a project's parts use is copied into the project's
  `symbols/`, so a project opens the same on any machine. The project's copy resolves first; updates are explicit.
  The catalog (`IPartCatalog`) also serves symbols, in the same priority order as parts.
- **Anchors (CORE-B3).** `SymbolDef` and `LibrarySymbol` get `Anchors: [{ Name, Point, HAlign }]`, named `label.tag`,
  `label.description`, `label.part`, `xref`, `contacts`. A missing anchor falls back to the position used today.
- **Open categories (D-35, CORE-B5).** `PartCategory` is a value type over a string, with the 20 current values as
  constants. Their text in files does not change; a plugin adds namespaced values (`dcad.panel/din-rail`).
- **Project drawing settings (CORE-D1).** `ProjectSettings.Drawing` holds `TagFormat` and `DefaultSymbols` from this
  step, `CrossRefFormat` from U3.8 and `LabelTemplates` when a text first uses them. They are project data because
  PDF and reports must match the screen on every machine.
- **Part artwork (D-30, CORE-B2).** `Part.Artwork` by view kind is added in U4.8 by the same rules; this ADR fixes
  only that `Part.Symbols`, `Housing.FaceOutline` and `Mechanical` stay where they are.

## Consequences
+ A new relay is a pin map, not a new drawing; the look of all relays is fixed in one file.
+ Nothing below the resolver changes: wires still reference pins (ADR 0001), and a symbol stays a drawing only.
+ The generator is the last step, so every part can always be drawn.
− Two sources of symbols for one part (own, mapped); the validator rejects a map that names a missing pin or symbol.
− Embedded symbols duplicate data on disk, as embedded parts do (ADR 0012).
− A default symbol's pin order is a convention: a part whose pins are in another order needs its own map.
