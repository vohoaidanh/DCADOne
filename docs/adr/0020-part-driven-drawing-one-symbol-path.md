# ADR 0020 — Part-driven drawing: one symbol path, default parts, a drawing per view

- Status: Accepted (2026-11-13, with [CR-09](../ui/decisions.md#4-change-requests)); amends ADR 0018 (resolution,
  category defaults, D-30) and ADR 0019 (where `defaultFor` lives)
- Superseded in part (2026-12-13) by [ADR 0023](0023-functions-parts-and-devices-the-eplan-way.md): §1 (a part draws through its role
  map) and the part-own drawings - a part has no drawing; its functions are drawn by their blocks' symbols.

## Context
ADR 0018 draws a role of a part from the first of four sources: the part's own `Part.Symbols`, `Part.SymbolMaps` with a
library symbol, the category default of `ProjectSettings.Drawing.DefaultSymbols` (pins taken in order, used only when the
pin counts are equal), and the generated box. On 2026-11-13:

- no bundled part has its own `symbols`; only tests build one;
- the category defaults draw three bundled parts (`fuse-ato-10a`, `fuse-ato-15a`, `lamp-h7-12v-55w`); they match pins by
  order, which S2b's template parts already replace with a real pin map;
- two ways to give a part a drawing make the part editor (S4) and an update from the library (S6) handle both, and a
  part change (`ChangeDevicePart`) can fall from one source to another, turning a drawn contact into a generated box.

The owner chose **part-driven drawing** (2026-11-13): what is drawn is always a complete part from the start, the
generic templates being complete parts too; a symbol taken from the Symbols tab places its default part. Devices are
drawn in pieces on many pages and later in other views (Harness U4, Layout plugin), each piece pointing to one device
(CR-09, [device-functions.md](../ui/schematic/items/device-functions.md)).

## Decision
1. **One schematic path.** A role of a part is drawn by `Part.SymbolMaps[role]` with its library symbol, else by the
   generator (`DefaultSymbolGenerator`, every pin shown). `Part.Symbols` is removed from Core, IO, the schemas and the
   validator. A part that needs a drawing of its own (an ECU, a fuse box) ships a library symbol with `palette: false`
   in its library, embedded in the project like any other (ADR 0018). `SymbolDef` stays as the resolved form the
   Canvas, the Engine and the validator see; it is no longer stored in parts.
2. **No category defaults.** `DrawingSettings.DefaultSymbols`, `StandardDefaultSymbols`, `DefaultSymbol`, its DTO,
   schema entry and `SETTINGS_DEFAULT_SYMBOL_DUPLICATE` are removed. The three bundled parts get `symbolMaps`; a part
   with no map is drawn by the generator. Project files keep format version 1 (CR-04); the reader disallows unknown
   keys, so a part with `symbols` or a project with `defaultSymbols` no longer reads (no tracked file has them,
   checked 2026-11-13).
3. **Default part of a symbol.** `defaultFor` moves from `PartTemplate` to `Part` (`Part.DefaultFor: ValueList<SymbolRef>`).
   The default part of symbol S is the first part, in catalog priority (project, library sources in order, bundled),
   whose `defaultFor` names S and whose `symbolMaps` draw S. A real part may be a default (a company's standard relay);
   it does not become generic (`PartTemplates.IsGeneric` is unchanged). `PART_TEMPLATE_SYMBOL_UNMAPPED` becomes
   `PART_DEFAULT_SYMBOL_UNMAPPED`.
4. **A drawing per view.** The schematic draws shared, standard library symbols, because IEC 60617 makes every relay
   look the same. Harness and Layout draw the part's own real shape: `Housing` (face outline, cavities) and
   `Mechanical` now, `Part.Artwork[viewKind]` from U4.8 (CORE-B2). D-30 is amended: `Part.Symbols` is not kept.
5. **The pin is the meeting point.** A symbol role maps symbol pins to part pins; a harness cavity is a part pin; a
   wire ends on a part pin. A part change matches roles by kind and order and pins **through the symbol pins** of the
   two parts' maps (MD-10), and moves cavity assignments with their pins, so all views follow one mapping.
6. **Optional symbol pins.** A library symbol pin may be `optional`; a map must name every other pin. An optional pin
   a part does not map is not drawn, with the primitives bound to it (`Primitive.Pin`: its stub, its label). Pins never
   move when others are hidden, so wires drawn to them keep their place across part changes. Symbol pin ids name
   functions (DIN 72552 where it has one); part pins keep the maker's names.
7. **When a new symbol.** Only for a different picture or pin layout, never for a different pin count. Two symbols
   for one kind of device (an alternator with all pins, one with two) use the same pin ids, so parts and part changes
   match through them.

## Consequences
+ One place gives a part its schematic drawing; the part editor (S4), the symbol editor (S5) and the update from
  library (S6) deal with one source.
+ The Symbols tab and the Parts tab place the same thing (a part), and a user or company sets which part a symbol
  places by `defaultFor` in its own library.
+ A part change cannot fall back to a generated box unless the new part really has no drawing for the role.
− A part with a special drawing needs a second file (its symbol) instead of an inline drawing.
− Tests that build parts with inline `Symbols` or rely on category defaults are rewritten (about 18 test methods in
  Core, Canvas, IO and App).
− `defaultFor` on a real part is a new field; two parts naming the same symbol in one library is a library problem
  shown by the Library Manager (LB-08), not an error.
