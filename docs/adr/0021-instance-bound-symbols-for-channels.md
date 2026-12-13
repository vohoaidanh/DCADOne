# ADR 0021 — Instance-bound symbols: I/O points and pin groups of ECUs, controllers and connectors

- Status: Accepted (2026-11-13, with [CR-09](../ui/decisions.md#4-change-requests)); extends ADR 0018 and ADR 0020;
  builds on ADR 0015 (I/O channels)
- Superseded (2026-12-13) by [ADR 0023](0023-functions-parts-and-devices-the-eplan-way.md): a placed symbol is no longer one of three
  kinds (role, bound, generated with `PinSubset`); it draws a device function, and ECU channels are device functions.

## Context
A device is drawn in pieces (CR-09, [device-functions.md](../ui/schematic/items/device-functions.md)). Two kinds of
device divide differently:

- **Function pieces, declared by the part.** A relay (coil, contacts), a safety relay (supply, input circuits, safety
  and auxiliary contacts), a contactor, a multi-pole switch. The part lists its roles in `SymbolMaps`; this works today.
- **Channel pieces, chosen by the drawer.** An ECU, a vehicle controller, later a PLC, a connector, a terminal strip.
  The drawer shows *one output* (`A1 · Q0.3 / HS_03`) on the lamp page, *a group of eight outputs* as one block on the
  lighting page, the supply pins on the power page. A part cannot declare a role for each of a hundred channels, nor
  each grouping a drawer may want.

Today a channel piece can only be the generated box with a `PinSubset`. The common way of other tools (EPLAN's PLC
connection points and PLC boxes) is to take an *output* or *input block* symbol from the library and then say which
device and which channel it is. dcad cannot keep that symbol once it belongs to the ECU, because a `SymbolInstance`
draws only a role of the part or the generated box.

Fifteen call sites decide how an instance is drawn, each with its own `SymbolId` / `PinSubset` logic
(`SceneBuilder.cs:320`, `DocumentValidator.cs:686` and `:819`, `CrossReferenceBuilder.cs:150`,
`ChangeDevicePart.cs:198`, `PinPickerViewModel.cs:117`, `SheetEditorViewModel.cs:453`, `PropertiesViewModel.cs:217`,
`SymbolLookup.cs:23`, `GroundPlacement.cs:32`, `PageCommands.cs:747`, `DeviceLocationsViewModel.cs:75`, …).

## Decision
1. **Three ways to draw a symbol instance, exactly one per instance.**

   | Kind | Fields | Drawing | Pins shown |
   |---|---|---|---|
   | Role | `SymbolId = role` | the part's `SymbolMaps[role]` + its library symbol (ADR 0020) | the map's pins |
   | Bound | `Library = SymbolRef`, `Binding = { symbolPin → LocalPinRef }` | that library symbol with the instance's own map | the mapped pins |
   | Generated | neither (`PinSubset` optional) | `DefaultSymbolGenerator` | `PinSubset`, or all pins |

   `SymbolInstance + Library: SymbolRef?` (JSON `library`) and `+ Binding: ValueDictionary<string, LocalPinRef>` (JSON
   `binding: [{ symbolPin, port, pin }]`, the same shape as a part's map), written only when set; the sheet file's
   `symbol` (the role) and `pins` (the pin subset) keep their meaning. Format version 1 (CR-04).
2. **One resolver.** `SymbolResolver.ForInstance(document, catalog, part, device, instance)` returns the `SymbolDef` of
   any instance (role, bound or generated) and `ShownPins(...)` its pins. Every call site above goes through it;
   `SymbolLookup` caches it per document. No other code reads `SymbolId`, `Symbol`, `PinMap` or `PinSubset` to decide a
   drawing.
3. **Validation** (`DocumentValidator`, errors): `SYMBOL_INSTANCE_MIXED` (role together with `Symbol`, or `PinSubset`
   with `Symbol`); `SYMBOL_INSTANCE_SYMBOL_MISSING` (the library symbol does not resolve); `SYMBOL_INSTANCE_MAP_INCOMPLETE`
   (a non-optional symbol pin unmapped, ADR 0020 §6); `SYMBOL_INSTANCE_PIN_MISSING` (a mapped part pin the device lacks,
   with `DynamicPinCount`); `SYMBOL_INSTANCE_PIN_TWICE` (two symbol pins on one part pin).
4. **Kinds on symbol pins.** `LibrarySymbolPin + IoKind: IoKind?` (JSON `ioKind`): the channel kind the pin takes. A
   bound pin on a part pin whose `IoChannel` does not support that kind (`IoChannel.Supports`, or the kind configured in
   the device's `IoAssignments`) is a DRC **warning** ELEC006, never an error: a drawer may show a configurable pin before
   configuring it. A symbol pin with no `ioKind` takes any pin.
5. **Embedding.** Every library symbol a bound instance names is embedded in `ProjectDocument.LocalSymbols` like a
   mapped one (`UsedParts.Embed` walks instances as well as parts).
6. **Pieces and pins.** A part pin belongs to at most one piece of a device in the device-functions sense (MD-01):
   pins shown by bound and generated instances are *pin pieces*; DATA006 warns when a pin is shown by two instances of
   any kind; the device tree lists free pins and free channels by kind.
7. **Changing what a bound instance is.** A Core command `BindSymbolPins(SheetId, SymbolInstanceId, DeviceId?,
   ValueDictionary<string, LocalPinRef>)` sets its device and map in one step: wire ends on the old pins move to the
   new pins **by symbol pin** (symbol pin `Q0` was on X1:12 and is now on X1:20: the wire end moves to X1:20). Moving
   to another device is a join (MD-03) and follows its rules (provisional device removed when empty, harness data
   refuses).
8. **Role instances stay as they are.** Relays, safety relays and switches keep function pieces from the part; a
   bound instance is for pins no role covers. A part change (MD-10) keeps a bound instance when the new part has pins
   for its map after the pin map, else turns it into a generated instance of the pins that remain (warning in the
   dialog).

## Consequences
+ The EPLAN way works: take *output*, *input block 8*, *CAN* from the Symbols tab, then say which ECU and which channel;
  the drawing keeps the chosen symbol.
+ One resolver replaces fifteen local decisions, so role, bound and generated instances behave the same in the
  canvas, cross-references, DRC, pin pickers and properties.
+ Connectors and terminal strips get nicer single-pin drawings with the same mechanism, later.
− A second kind of map (per instance) next to the part's maps; the validator keeps them apart.
− Every call site that reads `SymbolId` / `PinSubset` is touched once.
− ECU pinout grids and Excel pinout import (M6-T8) still come after S9; until then channels come from the part file or
  the S4 part editor.
