# S2c work plan — parts, symbols and devices reorganised

> Spec area of [docs/ui](README.md) · Step **S2c** of [PLAN.md](PLAN.md) · Decisions: [CR-09](decisions.md#4-change-requests),
> D-49…D-62, [ADR 0020](../adr/0020-part-driven-drawing-one-symbol-path.md), [ADR 0021](../adr/0021-instance-bound-symbols-for-channels.md)
> · Items: [device-functions.md](schematic/items/device-functions.md) (MD-01…MD-15). Written 2026-11-13 from a read of the code at commit b4b5fde; line numbers are from that commit.

This file is the build order: what is removed, changed and added, file by file, with the tests that prove each slice.
The behaviour of each item is in device-functions.md; this file does not repeat it.

---

## 1. Target model

```
LibrarySymbol (symbols/<ns>/<id>.json)            shared drawing, IEC 60617, knows no part
  pins: [{ id, position, outward, optional? }]     id = function name (DIN 72552 where one exists)
  graphics: [primitive { …, pin? }]                a primitive with `pin` is drawn only when that pin is shown
        ▲ symbolMaps[role] (0..n per part, one symbol each)
Part (parts/<ns>/<id>.json)                       the DNA of one kind of device
  ports → pins (id = maker's name, io channel)     the only list of pins
  internalLinks                                    coil / contactNO / contactNC / fuse / short / load
  symbolMaps: [{ role, symbol, pins: symbolPin → port.pin }]   every non-optional symbol pin mapped
  defaultFor: [SymbolRef]                          this part is what that symbol places (moved from template)
  template? derivedFrom? tagPrefix? housing? mechanical? artwork (U4.8)
        ▲ partId
Device (devices.json)                             one physical device: tag, part, location, harness connectors
        ▲ deviceId                     ▲ PinRef(device, port, pin)
SymbolInstance (sheets/*.json)          Wire (wires.json)
  exactly one of: role (function piece, from the part's map)
                  symbol + pins (bound: a library symbol with its own map, channel pieces, ADR 0021)
                  none + pinSubset (generated box)
```

**Rules that hold after S2c.**
1. A role is drawn by its symbol map and library symbol, else by the generator. Nothing else (D-53).
2. Every symbol belongs to one device; a symbol drawn first has a provisional device and is joined later (D-50).
3. Symbol pins are functions; part pins are the maker's names; the map translates. Optional symbol pins that a part
   does not map are not drawn; pins never move (D-56, D-57).
4. A new symbol is made only for a different picture or pin layout, never for a different pin count (D-58).
5. A part change matches pieces by function and pins through symbol pins (relays) or I/O channels (ECUs) (D-55).
6. Function pieces come from the part (relay, safety relay, switch); channel pieces are chosen by the drawer and drawn
   bound or generated (ECU, controller, connector) (D-59). One resolver decides every drawing (D-60).

---

## 2. Summary

| | What | Where |
|---|---|---|
| **Remove** | `Part.Symbols`, `Part.FindSymbol`, inline-symbol checks of `PartValidator`, `SymbolDefDto` in part files | Core, IO, `part.schema.json` |
| **Remove** | `DrawingSettings.DefaultSymbols` / `StandardDefaultSymbols`, `DefaultSymbol`, `SETTINGS_DEFAULT_SYMBOL_DUPLICATE`, `DefaultSymbolDto` | Core, IO, `project.schema.json` |
| **Remove** | the defaults branch of `SymbolResolver.Maps` / `References`, the own-symbol branch of `Find` / `Roles` | Core |
| **Move** | `PartTemplate.DefaultFor` → `Part.DefaultFor` | Core, IO, schema, 37 bundled parts |
| **Change** | `LibrarySymbolPin + Optional`, `Primitive + Pin`; `SymbolResolver.Apply` skips unmapped optional pins and their primitives | Core, IO, schema |
| **Change** | `ChangeDevicePart + RoleMap`, split to a new device; `ChangePartViewModel` role rows | Core, Schematic module |
| **Change** | `CrossReferenceBuilder` contact image lists spare contacts with their kind | Engine, Canvas |
| **Change** | Design tab device nodes list free pieces; filter *Not fully placed* | Schematic module |
| **Add** | Engine `DeviceFunctions`; DRC `Data006PieceDrawnTwice`; Core `JoinSymbolToDevice`; command `JOIN` | Engine, DrcBasic, Core, module |
| **Add** | `SymbolInstance + Symbol + PinMap` (bound instances), `LibrarySymbolPin + IoKind`, `SymbolResolver.ForInstance` / `ShownPins` used by every call site, `BindSymbolPins`, DRC ELEC006, Channel combos in the Tool tab and Properties | Core, IO, Canvas, Engine, DrcBasic, App, module |
| **Add** | 12 I/O symbols, 2 safety symbols, templates `io-point-*` and `safety-relay-2ch` | `library/` |
| **Add** | symbols `alternator` (8 function pins) and `starter-motor` (45 optional) redrawn; templates relay-2co / 4co / 2no, switch-2pole; maps for fuse-ato-10a / 15a and lamp-h7 | `library/` |
| **Docs** | 04-domain-model §2, 05-file-format, 16-drawing-standard (pin layout rule), ADR 0018 status line, REP-03 | docs |

**File compatibility.** `DcadJson` disallows unmapped members (`DcadJson.cs:70`), so a part file with `symbols` or a
project with `defaultSymbols` fails to read after slice a. No file in `library/`, `samples/` (outside `.backup` and
the local `myTest*` folders, which are not tracked) has them (checked 2026-11-13). Format version stays 1 (CR-04).

---

## 3. Slices

Each slice: tests first for Core and Engine, related tests only, `dotnet format` clean, zero warnings, `/code-review`,
commit `feat(<area>): … [S2c x, MD-..]` with `-s`, a row in PLAN §4. The full suite runs after slice k.

### Slice a — one symbol path (CORE-F9, D-53)

**Core**
- `Library/Part.cs`: remove `Symbols` (line 41) and `FindSymbol` (line 74).
- `Library/PartValidator.cs`: remove the inline-symbol checks (the `part.Symbols` loops at lines 113–115 and 136–147:
  `PART_SYMBOL_DUPLICATE` for symbol ids, `PART_SYMBOL_ANCHOR_DUPLICATE`, the inline `PART_SYMBOL_PIN_MISSING`); keep
  the role and map checks (120, 127, 132).
- `Model/SymbolResolver.cs`: `Find` = map or null; `Roles` = mapped roles that resolve; `Maps` = `part.SymbolMaps`;
  `References` = the maps' symbols. Delete the pin-order default code.
- `Model/DrawingSettings.cs`: remove `DefaultSymbols`, `StandardDefaultSymbols`, `Default`. Delete
  `Model/DefaultSymbol.cs`.
- `Validation/DocumentValidator.cs`: remove the `SETTINGS_DEFAULT_SYMBOL_DUPLICATE` block (lines 166–173).
- `SymbolDef` stays (runtime form from the resolver and the generator).
- **One resolver, early** (ADR 0021 §2, without the bound kind yet): add `SymbolResolver.ForInstance` and
  `ShownPins` for role and generated instances and route the call sites listed in slice j1 through them now, so slices
  d…i read pins one way and j1 only adds the bound kind. No behaviour change; existing tests prove it.

**IO**
- `Dto/PartFileDto.cs`: remove `Symbols` (line 36) and `SymbolDefDto` (line 141 on); `Mapping/PartMapper.cs` lines
  35 and 152.
- `Dto/ProjectFileDto.cs`: remove `DefaultSymbols` (line 79) and `DefaultSymbolDto`; `Mapping/ProjectFileMapper.cs`
  lines 157–160 and 209.
- `schemas/v1/part.schema.json`: remove `symbols`; `project.schema.json`: remove `defaultSymbols`.

**Library**: `generic/fuse-ato-10a`, `fuse-ato-15a` → map `symbol` to `dcad.iec/fuse` (1, 2); `lamp-h7-12v-55w` →
`dcad.iec/lamp` (X1.1, X1.2). `switch-headlamp` (4 pins) stays on the generator, as today.
**Samples**: `DCAD_UPDATE_GOLDEN=1` for `samples/headlamp.dcad` (its embedded copies of those parts get the maps).

**Tests**
- New helper per test project that builds parts (`tests/Dcad.Core.Tests/TestParts.cs`, `Dcad.Canvas.Tests/TestParts.cs`,
  `Dcad.Engine.Tests/TestParts.cs`): `TestSymbols.Map(part, role, LibrarySymbol)` returns the part with a map and the
  symbol to embed; `TestSymbols.Embed(document, …)` adds it to `LocalSymbols`. Inline `new SymbolDef` in test parts
  becomes this (16 files, listed by `grep -rln "new SymbolDef" tests`).
- Rewritten: `SymbolResolverTests` (own-wins and defaults cases deleted; map-only and generator cases kept),
  `DrawingSettingsTests` (defaults cases deleted), `ReaderTests` (8 `defaultSymbols` cases → one test that a project
  with `defaultSymbols` is rejected), `LibrarySymbolsTests`, `LibrarySymbolSceneTests`, `RandomDocuments`,
  App `ChangePartAndStatusTests`, `SheetEditorViewModelTests`, `ExportSampleSchematicTests`.
- New: `SymbolResolverTests.APartWithoutMapsIsDrawnByTheGenerator`, `LibraryTests`: the three parts resolve their maps.

**Docs (same commit)**: 04-domain-model §2 rows `Symbols` / `SymbolMaps`; 05-file-format (part `symbols`, project
`defaultSymbols` paragraph at line ~102); ADR 0018 status line "amended by ADR 0020"; core-changes CORE-B1 note.
**Done when**: `grep -rn "DefaultSymbols\|FindSymbol\|SymbolDefDto" src plugins` is empty; Core, Canvas, Engine, IO,
App tests touched are green; the headlamp sample renders as before (golden PDF / scene tests).

### Slice b — default part of a symbol (D-54, MD-11 core)

- Core: `Part + DefaultFor: ValueList<SymbolRef>`; remove `PartTemplate.DefaultFor` (`PartTemplate.cs:17`).
  `PartTemplates.DefaultFor` (`PartTemplates.cs:44–53`) reads `Part.DefaultFor` of any part, catalog priority as today
  (project, then sources). Rename `PART_TEMPLATE_SYMBOL_UNMAPPED` → `PART_DEFAULT_SYMBOL_UNMAPPED`, checked on every part
  (`PartValidator.cs:170`).
- IO: `PartFileDto.DefaultFor` at part level (from `PartTemplateDto`, line 69); `PartMapper` lines 54, 171; schema.
- Library: move `defaultFor` out of `template` in the 37 files that have it (script, reviewed diff).
- Module: `SymbolPlacement.cs:75` unchanged in behaviour.
- Tests: `PartTemplatesTests` (8 refs), `LibraryTemplatesTests` (9 refs) updated; new: a real part with `defaultFor` is the
  default and is not generic; a project part wins over the catalog.

### Slice c — optional symbol pins and pin-bound graphics (D-56, D-57, MD-12, MD-13)

- Core: `LibrarySymbolPin(string Id, Point2 Position, Direction Outward, bool Optional = false)`;
  `Primitive + Pin: string?` (the symbol pin the primitive belongs to: its stub, its pin text).
  `SymbolValidator`: `SYMBOL_PRIMITIVE_PIN_UNKNOWN` (a primitive names a pin the symbol lacks),
  `SYMBOL_ALL_PINS_OPTIONAL`. `PartValidator`: a map must name every **non-optional** symbol pin (message of
  `PART_SYMBOL_PIN_MISSING` says which).
  `SymbolResolver.Apply`: an unmapped optional pin gets no anchor and its primitives are left out; an unmapped
  non-optional pin still returns null.
- IO: pin `optional` (written only when true), primitive `pin` (written only when set) in `CommonDtos.cs` base primitive
  DTO and the symbol DTO; `symbol.schema.json`.
- Library: redraw `dcad.iec/alternator` per MD-13 (B+ top, B- bottom; IG, S, LIN left; D+, W, DF right; all but B+
  optional; stubs carry `pin`); `dcad.iec/starter-motor`: `45` optional. Update `generic/alternator` and
  `generic/starter-motor` maps (the alternator template keeps B+, D+, W; port B+ as a stud and X1 as the plug is left to
  the S4 part editor).
- Docs: 16-drawing-standard §1 pin layout rule (supply top, ground bottom, control and signals spread on both sides, an
  optional pin is never the only one on a side); symbol-editor.md SD-04 gets the *Optional* check box and the *all
  optional pins hidden* preview (S5 builds them).
- Tests: `SymbolResolverTests`: an optional pin unmapped is not drawn and its stub is gone; a non-optional pin unmapped
  still fails; `SymbolValidatorTests` for the two codes; `LibrarySymbolsTests` round-trip; Canvas snapshot of the
  alternator with 2, 4 and 8 pins mapped.

### Slice d — functions of a device and DATA006 (MD-01, MD-06)

- Engine: new `Dcad.Engine/Devices/DeviceFunctions.cs` (`Of(document, catalog, deviceId)`), `DeviceFunction` record
  (role or pin group, kind, pin text, placements); cached per snapshot next to `CrossReferenceCache`.
- Plugin: `plugins/Dcad.Plugins.DrcBasic/Data006PieceDrawnTwice.cs`, registered in `BasicDrcRules.All`; strings in its
  resources (en, vi).
- Check `ChangeDevicePart.FollowSymbol` (line 195): a role the new part lacks is today turned into the generated symbol;
  slice f replaces this, slice d only records it in a test.
- Tests first: `DeviceFunctionsTests` (cases of MD-01, including `generic/bcm-48` with two pin-subset symbols),
  `Data006Tests`.

### Slice e — role names, bundled relays, the piece count (MD-07, D-49)

- Library: `generic/relay-2co`, `relay-4co`, `relay-2no`, `switch-2pole` (templates, tag prefix, internal links, maps,
  pin ids of MD-07); SF-08 table in symbol-first.md gets the rows.
- Module: `Devices/ChangePartViewModel.cs` *Compatible* also requires, per contact kind, at least as many roles as the
  device has placed (reads `DeviceFunctions`).
- Tests: `LibraryTemplatesTests` rows; `LibraryStoreTests` counts; `ChangePartAndStatusTests` piece filter.

### Slice f — change part by function (MD-10, D-55)

- Core: `ChangeDevicePart + RoleMap: ValueDictionary<string, string>` (old role → new role) and
  `Split: ValueList<string>` (old roles moved to a new device with the old part). `FollowSymbol` uses `RoleMap`; a role
  neither mapped nor split keeps today's rule. Split runs inside the command's result (new device, symbols, their wire
  ends), so it stays one step.
- Core helper `PartMatch.Suggest(oldPart, newPart, placedRoles)`: role map by kind and order, pin map through symbol
  pins, then by I/O channel kind and channel name (ECUs), then by pin id.
- Module: `ChangePartViewModel` / `ChangePartDialog.axaml`: role rows above the pin rows; role-driven pin rows
  read-only; `(split to new device)` / `(delete symbol)` choices; strings en + vi.
- Tests first: `ChangeDevicePartTests` and `PartMatchTests` (micro relay → relay-2co; NC onto NO-only; 3 contacts onto 2CO
  splits; bcm-48 → a 50-pin ECU by channel; undo); App dialog tests.

### Slice g — contact image v2 and the main piece (MD-04, MD-05, D-51, D-52)

- Engine: `CrossReferenceBuilder.ContactImage` (line 128) reads `DeviceFunctions`; lines for free contacts; kind per line
  (`ContactImageLine + Kind`, `+ IsSpare`).
- Canvas: the contact image render item draws the kind glyph and `—`; project setting `ShowSpareContacts` in the
  cross-reference group (`DrawingSettings` + IO + schema, default true).
- Tests: Engine cross-reference tests; Canvas snapshots (4CO with 2 placed, setting off, contact drawn twice).

### Slice h — device tree (MD-02)

- Module: `Navigation/DesignTabViewModel.cs` — `DesignDeviceNode` (line 81) already has `Symbols` and `Pins`; add
  `Functions` (placed and free, from `DeviceFunctions`), `FreeCount`, commands *place free piece* and *jump*;
  filter `NotFullyPlaced` replaces *Unplaced*; `DesignTabView.axaml` templates; strings of MD-02.
- Tests: `DesignTabTests` rows of MD-02.

### Slice i — join a symbol to a device (MD-03, CORE-F8, D-50)

- Core: `Commands/Sheets/JoinSymbolToDevice.cs` (failures `JOIN_NO_FREE`, `JOIN_PIN_MISSING`, `JOIN_SAME_DEVICE`,
  `JOIN_LOCKED`, `JOIN_HARNESS_DATA`); shares the wire-end follow code with `ChangeDevicePart` (extract to
  `DocumentEdits.MovePins`).
- Module: Properties tag edit and on-page tag edit ask *Join* on a duplicate tag; context menu *Join to device…* with a
  device picker; `JOIN` / `JN` in `PageCommands`; ribbon item if the Devices tab has a slot (SR-DEV, generated layout).
- Tests first: `JoinSymbolToDeviceTests` (MD-03 list); App: tag question, picker, command.

### Slice j — instance-bound symbols, I/O symbols, safety relay (ADR 0021, MD-14, MD-15, D-59…D-62)

May be committed as j1 (Core + resolver), j2 (library + DRC), j3 (UI).

**j1 Core and the one resolver**
- `Model/SymbolInstance.cs`: `+ Symbol: SymbolRef?`, `+ PinMap: ValueDictionary<string, LocalPinRef>`.
- `Library/LibrarySymbolPin.cs`: `+ IoKind? IoKind` (after `Optional`).
- `Model/SymbolResolver.cs`: `ForInstance(document, catalog, part, device, instance)` → `SymbolDef` (role → `Find`;
  bound → `Apply` with the instance's map; generated → `null`, the Canvas generator draws it) and
  `ShownPins(document, catalog, part, device, instance)` → `IReadOnlySet<LocalPinRef>`. `SymbolLookup` gets the same pair,
  cached per instance id.
- The call sites were routed through them in slice a; j1 adds the bound branch. The list, for review:
  `Canvas/Rendering/SceneBuilder.cs:320`, `Core/Validation/DocumentValidator.cs:686` and `:819–829`,
  `Engine/CrossReferences/CrossReferenceBuilder.cs:150` (`ShownPins` removed there),
  `Core/Commands/Devices/ChangeDevicePart.cs:195–205` (`FollowSymbol`: bound maps follow `PinMap`; a bound pin the new
  part lacks turns the instance into a generated one of the remaining pins), `Modules.Schematic/Pages/PinPickerViewModel.cs:117`,
  `SheetEditorViewModel.cs:453`, `App/ViewModels/PropertiesViewModel.cs:217–225`, `Pages/GroundPlacement.cs:32–48`,
  `Pages/PageCommands.cs:747`, `Pages/DeviceLocationsViewModel.cs:75`, `Navigation/PartItem.cs:45`,
  `Pages/SymbolPlacement.cs:124`, Engine `DeviceFunctions` (slice d).
- `DocumentValidator`: `SYMBOL_INSTANCE_MIXED`, `SYMBOL_INSTANCE_SYMBOL_MISSING`, `SYMBOL_INSTANCE_MAP_INCOMPLETE`,
  `SYMBOL_INSTANCE_PIN_MISSING`, `SYMBOL_INSTANCE_PIN_TWICE`.
- `Model/UsedParts.cs` (`Embed`, line 63): embeds symbols named by bound instances.
- Commands: `PlaceSymbol` accepts a bound instance (validator does the checks); new
  `Commands/Sheets/BindSymbolPins.cs` (device + map; wire ends move by symbol pin; another device = join through
  `DocumentEdits.MovePins` of slice i, same refusals); `SetSymbolVariant` refuses a bound instance
  (`SYMBOL_VARIANT_BOUND`) — a bound symbol is changed by binding, not by variant.
- IO: `SheetMapper.cs:32` writes / reads `symbol` and `pins` (`[{ symbolPin, port, pin }]`, sorted by symbol pin);
  symbol pin `ioKind`; `sheet.schema.json`, `symbol.schema.json`; 05-file-format §sheets.
- Tests first: `SymbolResolverTests` (three kinds, `ShownPins` of each), `DocumentValidatorTests` (five codes),
  `BindSymbolPinsTests` (move a channel with a wire; bind to another device = join; undo), `ChangeDevicePartTests`
  (bound instance kept / turned generated), IO round-trip and a reader test that `symbol` with `symbolId` is rejected by
  the validator, `UsedPartsTests` (embedding). Existing Canvas, Engine, App tests stay green with no edits (proves the
  routing changed nothing for role and generated instances).

**j2 Library and DRC**
- Symbols: the twelve I/O symbols of MD-14 and `safety-supply`, `safety-input` (names en + vi, category `io` /
  `safety`, keywords, anchors `label.tag`, `label.channel.<pin>`); `SymbolAnchorNames + Channel(pin)`.
- Templates: `generic/io-point-out`, `io-point-in`, `io-point-ai`, `io-point-can` (with `defaultFor`),
  `generic/safety-relay-2ch` (MD-15).
- DRC: `plugins/Dcad.Plugins.DrcBasic/Elec006IoSymbolKindMismatch.cs`, registered in `BasicDrcRules.All`, strings
  en + vi; reads the device's `IoAssignments` for configured kinds.
- Canvas: the channel texts at `label.channel.<pin>` (channel name, else part pin name), like the tag text.
- Tests: `LibrarySymbolsTests` / `LibraryTemplatesTests` rows; `Elec006Tests` (mismatch, configured alt kind, no channel
  data = silent); Canvas snapshots of `io-out-hs` and `io-block-8-hs` with 3 bound outputs.

**j3 UI**
- `PlaceToolOptionsViewModel` / `PlaceToolOptionsView.axaml`: *Channel* combo (shown when the symbol in hand has a pin
  with `ioKind`); `SheetEditorViewModel.PlaceSymbol.cs`: device choices with free channels of the kind, next free
  channel after each click, block fill, the no-free-channel message.
- `PropertiesViewModel`: *Device* and one *Channel* row per symbol pin for bound instances and provisional I/O devices,
  running `BindSymbolPins`.
- `DesignTabViewModel`: free channels grouped by kind (MD-14), Enter takes the I/O symbol bound to them.
- MD-03's join binds an I/O symbol when the target has free pins of its kind.
- Strings of MD-14 (Schematic resx en + vi), `IoKind` display names.
- Tests: App rows of device-functions.md §D for MD-14; `SymbolsTabTests` (category `io` listed).

### Slice k — lists agree, default part shown, acceptance (MD-08, MD-11 UI)

- Module: Tool tab *Device* combo, `PD` (`PD K1` takes the first free piece, `K1 is fully placed`), Quick insert source
  read `DeviceFunctions`; Symbols tab row second line = default part; Tool tab *Part* combo starts on it.
- Run the full suite; walk device-functions.md §D; PLAN §4 row "S2c (build done)"; CLAUDE.md status.

---

## 4. Risks and how they are checked

| Risk | Check |
|---|---|
| A bundled or sample part loses its drawing in slice a | `LibraryTests`: every bundled device part with a symbol-bearing category resolves a map or is listed as generator-drawn on purpose (`switch-headlamp`, `bcm-48`) |
| Hidden optional pins leave a symbol lopsided | Canvas snapshots in slice c; the layout rule in 16-drawing-standard; owner looks at the alternator at the gate |
| A part change moves wires to wrong pins | `PartMatchTests` pair by symbol pin, never by position, when both parts map the role |
| Harness data dropped by join or split | `JOIN_HARNESS_DATA`, `CHANGE_PART_SPLIT_HARNESS`: both refuse rather than move cavity assignments (built 2026-11-14; moving them with the pins is left to U4, where the harness side can show it) |
| Test rewrite in slice a is large | the `TestSymbols` helper first, then files one by one; the slice may be committed as a1 (Core + its tests) and a2 (IO, Canvas, App) |

## 5. Not in S2c (recorded, planned later)

| Item | Why later | When |
|---|---|---|
| ECU pinout grid, I/O list view, Excel import / export of pinouts (ADR 0015) | tables over the same channel data; S2c gives the drawing side (ADR 0021) | M6-T8, after S9 |
| Single-pin symbols for connector pins and terminal strips (bound instances) | same mechanism as MD-14, different library content | S7 or U4 |
| *Create symbol from part* (layout from the pin list, by connector or I/O kind) | symbol editor feature | S5 (SD item to add at its gate-in) |
| Symbols with the same pin ids swap for one another (simple ↔ detailed alternator) | needs a variant rule across symbols | after v1 |
| Part artwork per view (`Part.Artwork`) | Harness | U4.8 (CORE-B2) |
| Industrial PLC racks and modules | automation pack | v2 (ADR 0014) |
