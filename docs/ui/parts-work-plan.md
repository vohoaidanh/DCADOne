# Step P — parts, functions and devices, the EPLAN way (work plan)

Status: Approved 2026-12-05 (ADR 0023, CR-38); branch `feat/parts-model`. The bundled parts are dropped and rebuilt one by one
(P11); no conversion tool. Comes before CR-36 d…g and before U4 (harness).
Model: [ADR 0023](../adr/0023-functions-parts-and-devices-the-eplan-way.md). UI: CR-38 in [decisions.md](decisions.md).

## 1. Goal and rules

Owner, 2026-12-05 (after P1): continue, do not rebuild the app; three adjustments agreed - the part editor and the Library
browser are **written new in P9**, not migrated; **P4 and P5 run as one stretch** on the branch (the old library is dropped,
so nothing has to stay half old, half new for long); every slice **deletes what it replaced** before it is committed.

Goal: one meaning per word (function type, symbol, product group, part, device, function); a device with no part is
valid; parts are managed as EPLAN manages articles (product groups, technical data, function templates, table editing,
import / export); every question about parts has one place in Core that answers it; the app is smaller afterwards.

Rules for every slice:
- **Funnel first, swap second.** Readers are moved behind the one-place classes of ADR 0023 §4 *while the old model is
  still there* (behaviour unchanged, tests green); then the model under the funnel is swapped. No slice changes the model
  and its readers at the same time across more than one layer.
- The app builds, `dotnet format` is clean and the full suite passes after every slice; one commit (or a few) per slice.
- Core and Engine are test-first. Golden files change only in P4 and P5, with `DCAD_UPDATE_GOLDEN=1`, and the diff is read.
- Format version stays 1 (CR-04). No migrator and no conversion tool: the library's parts are rebuilt (P11).
- Each slice ends with the architecture test that keeps its funnel closed, so the old way cannot come back.

## 2. Slices

### P0 — decide (docs only)
- ADR 0023, CR-38, this plan; mockup `docs/ui/schematic/parts-management.html`: the Parts page (product-group tree,
  part table with in-place editing, detail with tabs by kind), the part form, the Devices navigator with functions, the
  Insert dialog's Symbol tab by function type.
- Glossary entries; `docs/04-domain-model.md` §2–§3 and `docs/05-file-format.md` drafted as "after P" sections.
- **Done when** the owner accepts ADR 0023 and CR-38 (or changes them).

### P1 — the funnel (no data change)
Move every reader of the part / device / symbol fields behind classes that answer the questions of ADR 0023 §4, written
over today's model:
- Core `DevicePins` (pins of a device: today from `Part.Ports` + `DynamicPinCount`), `DeviceProperties` /
  `PartProperties` (today over `Attributes`, `OwnAttributes`, `StandardAttributes`, `FreeAttributes`), `PartKinds` (today
  from `PartCategory.IsDevice` and the optional blocks).
- Engine `FunctionPlacements` (today's `DeviceFunctions` renamed; the "piece" becomes "function" in code).
- Core `SymbolResolver.ForInstance` stays the only way to what a placed symbol draws.
- Readers moved: about 54 files reading `Device.PartId`, 46 using `PartResolver`, 27 `PartPins`, 24 `DynamicPinCount`,
  14 `PinSubset`, 15 `Part.Attributes`.
- Architecture tests: `Device.PartId`, `DynamicPinCount`, `PinSubset`, `Binding`, `Part.Ports`, `Part.Attributes`,
  `Part.SymbolMaps` are read only inside Core's funnel classes, `Dcad.IO.Project` and the Library module's part editor
  (which edits them; it moves in P9).
- **Done when** the suite passes with no behaviour change and the new architecture tests pass.
- **Built 2026-12-05.** a: Core `DeviceParts` (`MainId`, `TryMain`, `All`, `Uses`, `MainText`, `SameParts`, `NewLike`) and
  `DevicePins` (`Of`, `Has`, `Definition`, `Links`, `MayDiffer`), every reader moved; b: a part's values through
  `PartAttributes` (`Stored`, `StoredValues`); c: `PartKinds` (`IsDevice`, `HasDynamicPins`). `PartsModelFunnelTests` keeps
  them closed (the stand-in files are listed until P6). Not funnelled: the symbol-instance fields (`SymbolId` as role,
  `PinSubset`, `Library`, `Binding`, `Kind`) - their meaning changes in P5, so their about fifteen readers (Core
  `SymbolLookup`, `SymbolTextFields`, `UsedParts`; Engine `CrossReferenceBuilder`, `PartMatch`; the Schematic module's
  `SymbolChannels`, `PinsShownViewModel`, `DeviceLocationsViewModel`, `SymbolVariantChoices`, property builders) are
  rewritten there.

### P2 — library vocabulary (additive)
- Core: `FunctionDefinition` (points fixed or `min`, default names, links, `main`, I/O kind), `FunctionTypes` (catalog +
  project copies), `ProductGroup` (id, parent, kind, tag prefix, property ids, starting functions), `PartKind` (open
  value, known: device, housing, terminal, seal, wire, cable, accessory). Validators for each. Test-first.
- Library data: `library/functions/dcad.json` (about 40 types: coil, contacts NO / NC / CO, fuse, breaker, lamp, motor,
  switch kinds, sensor, resistor, capacitor, diode, splice, ground point, inline connector, black box, battery,
  alternator, the I/O channel kinds of ADR 0015, CAN / LIN node); `library/product-groups.json` (about 30 groups from
  today's categories and folders, with parents); `attribute-defs.json` renamed `properties.json`.
- IO readers / writers and `LibraryStore` load them; Sdk `ILibraryService.FunctionTypes` / `ProductGroups` /
  `Properties`; `Dcad.Sdk.Library.CategoryNames` reads group names from the data.
- Symbols get `function` (the converter writes it; the validator checks pins against the type, warning only in P2).
- **Done when** every bundled symbol names a type whose points match its pins, and nothing else changed.
- **Built 2026-12-05.** a: Core `FunctionTypeId`, `FunctionDefinition` (points matched **by name**, `Optional` points,
  `Accepts`, `LinksFor`), `FunctionTypes` (four built-in types, `TryFind`, `Validate`), `ProductGroup` / `ProductGroups`
  (inherit kind, prefix, fields; loop-safe), `PartKind`; `IPartCatalog.FunctionTypes` / `ProductGroups`. b: IO
  `FunctionTypesFile`, `ProductGroupsFile`, `LibraryStore` loads and checks them (`SYMBOL_FUNCTION_*` issues), packages
  carry them (`LibraryPackage.VocabularyOf`); schemas `functions` / `product-groups`; data `library/functions/dcad.json`
  (50 types) and `library/product-groups.json` (26 groups); the 59 symbols name their type. The Sdk gets no new member -
  `ILibraryService.Catalog` already gives both lists. Not yet: `properties.json` (renamed with the part model, P4) and
  `CategoryNames` from the groups (P9).

### P3 — tests own their parts
- A shared test kit `tests/Dcad.TestKit` (class library, test projects only): parts built in code (relay with coil and
  changeover contact, lamp, fuse, battery, switch, ECU with I/O channels, connector housing, wire type), a test catalog,
  document builders.
- The 37 test files that load the bundled library or name its parts (`generic/micro-relay-5pin`, `generic/lamp-h7` …) and
  the sample builders (`HeadlampSample`, `MachineSample`) use the kit; tests about library loading use a fixture folder
  under the test project.
- **Done when** the suite passes with `library/parts/` moved away (checked once by hand, then the architecture test
  "no test reads `library/parts`").
- **Built 2026-12-05.** `tests/TestLibrary` (manifest `dcad.test`, the 48 parts the tests and samples use, copied from the
  bundled library) is loaded before `library/` (`Repo.Libraries`, `BundledLibrary.Load(params roots)` - which now keeps the
  attribute definitions, function types and product groups too); the App tests copy its parts into their `library/parts`.
  Checked by moving `library/parts` away: the suite passed except timing budgets run under load (they pass alone). Removed:
  the two tests that asserted the bundled template set (stand-ins, ADR 0023). The embedded parts of the samples now record
  `dcad.test`. No architecture test: P4 deletes `library/parts`, after which any reliance fails at once.

### P4 — swap the part model
- Group ids become paths (`electrical/relays/mini`); `library/product-groups.json` is written again as the three-level
  tree of ADR 0023 §2 (domain, thirteen big groups, detailed groups) with each group's fields; `harness` stays empty.
- Core `Part` takes the ADR 0023 §2 shape: `Group`, `Properties`, `FreeProperties`, `ConnectionPoints`, `Functions`,
  `InternalLinks`, `Harness` (one of housing / terminal / seal / wire / cable, by kind), `Mechanical`, `Display`.
  Removed: `Template`, `DerivedFrom`, `DefaultFor`, `DynamicLinks`, `SymbolMaps`, `Attributes`, `OwnAttributes`,
  `Category`, the stand-in uses of `Provenance`.
- `PartValidator`: functions ↔ connection points (every point once, types fit), kind ↔ harness section, properties ↔
  group fields and quantities. `PartDiff` and `UpdateLocalPart.PinMap` follow functions.
- IO part mapper; `library/parts/` emptied (a README says the library is rebuilt in P11); the test kit's parts take the
  new shape; golden files written again and read.
- The funnel classes are re-implemented over the new `Part`; readers do not change (that is what P1 was for).
- The part editor gets the minimum to keep working (its Functions section edits `Part.Functions`); its redesign is P9.
- **Done when** the library loads with no validator error and the suite passes.
- **Built (a) 2026-12-06.** Scene snapshots of every page of both samples (`SampleSceneSnapshotTests`, the §3 check); the
  bundled parts deleted (`library/README.md` says why); `PartCategory` → `ProductGroupId` (a path, `Parent`, `Name`,
  `IsWithin`; the twenty constants point into the tree), `Part.Category` → `Part.Group`, part files `group`;
  `library/product-groups.json` is the three-level tree (86 groups, `electrical/other` for what fits no group yet), with no
  `parent` field; attribute definitions, symbols and the test parts name groups by path; `PartKinds.IsDevice` and the
  validator's completeness read the harness section; `TagPrefixes` walk up the path; group names come from the data -
  `CategoryNames.Of(catalog, id)` and `ReportText.Localize(table, language, catalog)`, library entries and catalog rows carry
  the name. Kept for P6: the stand-in fields of `Part` (`Template`, `DerivedFrom`, `DefaultFor`, `DynamicLinks`) - their
  code goes with the stand-ins.
- **Built (b) 2026-12-06.** `Part.Functions` (`PartFunction`: `Id`, `Type`, `Points` = type point → part pin, `Symbol`) replaces
  `SymbolMaps`; `Attributes` → `Properties`, `OwnAttributes` → `FreeProperties`, `Ports` → `ConnectionPoints` (files:
  `functions` with `points`, `properties`, `freeProperties`, `connectionPoints`); `attribute-defs.json` → `properties.json`.
  Checks: `PART_FUNCTION_*` in `PartValidator` and `SymbolValidator.CheckFunctions` (a symbol of another type is an
  error), `FunctionTypes.CheckPart` (unknown type, points the type does not take) run by `LibraryStore`. `PartPins.Fixed` /
  `PortCount`; the architecture test keeps `ConnectionPoints` inside Core, IO and the part editor, and `Part.Properties`
  inside the funnel. Removed: IO's `LegacyAttributes` and the pre-CR-19 unit readers (old files no longer open,
  ADR 0023 §6), `Quantities.TryGetByUnit`. Still on `Part` until P6: the stand-in fields; `PartFunction.Symbol` is required
  until P7 draws a function by its type. Open for P5 (invariant 1): a pin two functions use - the H4 lamp's 31 shared by
  its two filaments; the part validator does not forbid it yet. Kept for P10: the class names `AttributeDef`,
  `PartAttributes`, `AttributeDefsFile` (renamed with the part editor's rewrite).
  `PartKinds.SectionKind` / `Check`: `LibraryStore` reports a part whose group no library has (`PART_GROUP_UNKNOWN`) or
  whose harness section does not fit its group's kind (`PART_KIND_GROUP`). The harness and display data stay flat fields of
  `Part` (no `harness` / `display` object in the file): one section per kind is what the check holds.

### P5 — swap the device and symbol model
Split (2026-12-06), each step green. No separate funnel step for the symbol-instance fields: after the owner's decisions
most of their readers go rather than move (instance-bound I/O symbols - `SymbolChannels`, `BindSymbolPins`, ELEC006's
binding check -, pin subsets - `PinsShownViewModel`, `SetSymbolPins` -, role variants), so they are rewritten in the swap.
- **P5 a — data the decisions need, still in the old model.** Built 2026-12-06: function type `dcad/lamp-dual` and symbol
  `dcad.iec/lamp-dual`; the H4 test part is one function; `PART_FUNCTION_PIN_SHARED`; the two test ECU parts list a function
  per channel that has a type and symbol (`hs1`, `ls1`, `di1`, `ai1` …) and per pin pair (`power-1`, `supply-1`, `can-1`) -
  frequency, resistive and LIN inputs wait for their types; `machine-24v` draws the controller's channels as part functions;
  an I/O function shows its channel name like a bound symbol did (`SymbolTextFields`). The scene snapshots are unchanged but
  for the internal id of the twelve I/O drawings. The SymbolFirst tests of channel binding now test choosing and joining an
  ECU's functions.
- **P5 b — the swap** (below), commands and invariants test-first, IO, samples rebuilt, golden files read.
  Built 2026-12-06: `Device.Parts` (`DevicePart`: part, quantity), `Device.Functions` (`DeviceFunction`: type, points,
  `PartFunction`), `Device.Values`; `SymbolInstance.Function` (the function drawn; null = the generated box);
  `ProjectDocument.LocalFunctionTypes` / `LocalProductGroups` (project files `functions.json`, `product-groups.json`, embedded
  by `UsedParts.Embed` with the groups above); `DeviceParts.FunctionsOf` / `WithMain` / `Only`; `AddDevice`,
  `ChangeDevicePart` and `UpdateDevice` (on a part change; a symbol of a function the new part lacks shows the box) give a
  device its part's functions; `DocumentValidator`: `DEVICE_FUNCTION_NOT_IN_PART`, `SYMBOL_FUNCTION_MISSING`,
  `SYMBOL_FUNCTION_TWICE`, `DEVICE_PART_QUANTITY`, a device with no part is valid. Engine `DeviceFunctions` →
  `FunctionPlacements` (its records `FunctionPlacement`, `FunctionLocation`). Removed: instance-bound symbols
  (`SymbolInstance.Library` / `Binding` / `Kind`, `SymbolInstanceKind`, `BindSymbolPins`, `SymbolChannels`, channel binding
  when placing and joining, `PartMatch.FreeChannels` / `BindFree`, six strings), `DuplicateSheet` - *Duplicate page* is now
  a copy-paste (new devices, tags and wires; a function is drawn once), placing a fully drawn device again. ELEC006 checks the
  drawn function's symbol against the channel. The architecture funnel test reads `plugins/` too.
  **Moved to P6** (they exist only for the stand-ins): `Device.DynamicPinCount` and `SymbolInstance.PinSubset` - P6 replaces
  them with the connection functions of the owner's third decision.
- Core `Device`: `Parts` (`[{ PartId, Quantity }]`), `Functions`, `Values`; removed `PartId`, `DynamicPinCount`.
  `SymbolInstance`: `Function`, `Symbol`; removed `SymbolId`, `PinSubset`, `Library`, `Binding`, `Kind`.
  `ProjectDocument.LocalFunctionTypes`, `LocalProductGroups`.
- Commands (test-first): `AddDevice`, `AddFunction`, `RemoveFunction`, `PlaceFunction`, `AssignParts` (replaces
  `ChangeDevicePart`, keeps its pin map and wire re-pinning), `SetDeviceValues`, `JoinFunctions` (replaces
  `JoinSymbolToDevice`); `UpdateLocalPart` re-syncs device functions; `DeleteDevice`, `RenameDeviceTag`, paste, move and
  turn follow the new fields. `DocumentValidator` gets ADR 0023 §3's invariants.
- IO project mapper; the samples are built again by their code builders; golden files written again and read.
- Funnel classes re-implemented; `DevicePins` now reads functions for a device with no part.
- **Done when** both samples open, draw and number exactly as before (scene snapshot tests) and the suite passes.

### P6 — function blocks carry their data, the stand-ins go (ADR 0023 §8)
Three sub-slices, each test-first in Core and each leaving the suite green and the samples drawing as before.

**P6 a — blocks** (library vocabulary). *a1 built 2026-12-12:* links by name, block `properties`, `PartFunction.Values`
checked by `CheckPart`, `AttributeDef.Categories` gone (`PartAttributes.FieldsOf` = group + blocks), block fields in the
bundled library, the missing I/O kinds' blocks (the existing ids `io-di`, `io-ai`, … are kept; new ones follow them:
`io-ai-c`, `io-ai-r`, `io-fi`, `io-sensor-gnd`, `io-ground`, `io-canfd`, `io-lin`, `io-eth`). *a2 built 2026-12-12:* the
symbol pin `IoKind` and `LibrarySymbol.Category` gone; symbol lists (Library Manager, Insert) group by the block's group
(`FunctionTypes.GroupOf`, names in Sdk `CategoryNames.OfFunctionGroup`), a part made from a symbol starts in
`ProductGroups.StartingWith`; ELEC006 reads the block's `io` (a multi-channel block such as `io-block-8-di` has none).
- `FunctionDefinition`: `links` by point name (was by index), `properties` (the block's fields); `FunctionTypes.CheckPart`
  checks a part function's `values` against the block's fields (`PART_FUNCTION_VALUE_UNKNOWN`) and quantities.
- `AttributeDef.Categories` removed; `properties.json` gets the block fields (coil voltage / resistance / power, rated
  current NO / NC, rated voltage, lamp power, fuse rating, battery capacity and voltage, max / peak current, PWM max
  frequency, range min / max, resolution); `library/functions/dcad.json` and the test library's blocks list them.
- Every I/O kind of ADR 0015 gets its block (`dcad/io-digital-in`, `io-analog-in-v`, … `io-can`); the symbol pin
  `IoKind` and `LibrarySymbol.Category` go (the symbol's block says both).

**P6 b — parts**. *Built 2026-12-12:* `PinDef.Role` (`PinRole`, file key `role`); `PartFunction.Name` / `Alternatives`,
`Symbol` optional (drawn by the block's first symbol, `SymbolResolver.SymbolOf`, embedded with the part); Core
`PartFunctions` (`Of` with the one-block rule, `Links`) read by everything outside Core `Library` / `Commands`, IO and
the part editor (architecture test); `DevicePins.Links` = the blocks' links through the points + the part's bridges (a part
link repeated by a block counted once); `CheckPart` reports `PART_LINK_FROM_FUNCTION` and
`PART_FUNCTION_ALTERNATIVE_POINTS`; `PartAttributes.Stored` reads a piece's value after the part's own; the test library
rewritten (links the blocks give dropped, block-field values in their functions - `contactRating` = the contacts'
`ratedCurrentNO` -, one-block parts with no function list). **Moved to P6 c**, because they go with what replaces them:
removing `Template` / `DerivedFrom` / `DefaultFor` / `PartTemplates` (symbol-first placing makes a part-less device only
once such a device has the pins of its functions) and `DynamicLinks` (with `BuiltInParts`); ECU channels from pins to
functions (with `PinDef.Io` and the readers of channels). The part editor (P9 replaces it) lists a part's functions with
their symbols resolved when it opens one (`ComponentFunctions.Resolved`).
- `PartFunction`: `name`, `values`, `alternatives`; `symbol` optional. `PinDef.Function` renamed `Role`. `Part.Template`, `DerivedFrom`, `DefaultFor`, `DynamicLinks` removed with `PartTemplates`, `GenericPartFactory`
  leftovers and the `generic/` template parts.
- `PartFunctions.Of` (the one-block rule) - every reader of a part's functions goes through it (architecture test).
- `PartValidator`: an `internalLinks` entry that a block of the part already gives is an error
  (`PART_LINK_FROM_FUNCTION`); `alternatives` must have the template's points (`PART_FUNCTION_ALTERNATIVE_POINTS`).
- Test library and both samples rewritten: values move from `properties` to their functions, ECU channels from pins to
  functions, relays drop the links their blocks give, one-block parts drop their function list.

**P6 c — devices**
Split in four commits, each green: **c1** (built 2026-12-12) - a device with no part has the pins and links of its
functions through `DeviceParts.TryBody` (a part made of its functions, never stored; `DevicePins` reads every device
through it), `DeviceFunction.Values` / `Signal` / `Load` / `Notes` in the file, `AddFunction` / `RemoveFunction` /
`SetFunction` / `PlaceFunction`, invariant 1 for a device with no part (`DEVICE_FUNCTION_POINTS`, `_PIN_SHARED`,
`_TYPE_UNKNOWN`) and invariant 2 with alternatives; **c2** (built 2026-12-12) splice / ground point / inline connector
as devices of connection functions (`DynamicPinCount`, `BuiltInParts`, `DynamicLinks`, `PinSubset`, `SetSymbolPins` and
the PINS command / SR-SYM-06 go, CR-38): Core `ConnectionDevices` makes them (a splice or a ground point is one function
per place drawn, pins `P.k` across the device; the functions of a `ShortAll` block on one device are one node; an inline
connector is one fixed pair `1`-`2` per mated cavity, `M.n` - `F.n`); a temporary device is a device with no part and one
black-box function; a device with no part gets a harness connector per port of its functions and its body takes the
product group of its connection block (generator, pin numbers, Properties); GROUND / PD place a ground point's next place,
PD a splice's or a temporary device's next function; the samples' GP1 is one one-point place per page. Left for c4: the
New device dialog makes no splice or inline connector (they come back with symbol-first placing; the headlamp UI scenario
adds them through the store meanwhile); **c3** (built 2026-12-12) ECU channels as
functions (`IoAssignments`, `IoChannel`, `PinDef.Io`, `AssignIo` / `RemoveIoAssignment` go): Core `DeviceIo` is the one
reader of channels (`DeviceChannel`: kind from the device function's type, name and limits from the part function, signal /
load / notes / `loadCurrent` from the device function); the I/O list edits through `SetFunction` (a kind = the template or
an alternative type); `IoStatus.KindNotSupported` and the part editor's I/O kind / channel pin columns (CR-15) go - a
part's channels are its functions (P9's editor); invariant `DEVICE_FUNCTION_LOAD_MISSING` / `_LOAD_INVALID`; ELEC004's
subject is the function (`device:{id}:function:{fn}`); the test library's and machine-24v's controller parts moved
their pin channels into functions (new blocks `dcad/io-fi`, `dcad/io-lin`; `loadCurrent` on the output blocks); **c4** (built 2026-12-12) symbol-first placing makes a device with
no part (`Template`, `DerivedFrom`, `DefaultFor`, `PartTemplates` go) and `DeviceProperties`: Core `SymbolFirst` makes the
function a symbol drawn first gives a device (pins on port `P` named after the symbol's); a device's value is the first
number field of its blocks, the main block first, stored in the function's values (no presets); `DeviceProperties` is the
one reader of device and function values (architecture test); `SymbolInstance.Symbol` keeps the library symbol a placed
function was drawn with (embedded with the project, `SYMBOL_TYPE_MISMATCH`, dropped by `SymbolResolver.KeepChoice` when the
symbol joins or follows a part change to a function of another block); the Device combo adds a function to a device with no
part (*K1 · add …*, same tag = same device); Change part, Assign part and join read a device through `TryBody`, and a
device with no part matches by block (`PartMatch`: same block, an alternative, or a changeover for an NO / NC). Still left:
splices and inline connectors from the New device dialog (the headlamp UI scenario adds them through the store).
- `DeviceFunction`: `Values`, `Signal`, `Load`, `Notes`; `Device.IoAssignments`, `PinDef.Io` and `Device.DynamicPinCount` removed;
  `SymbolInstance.PinSubset` removed; `BuiltInParts` removed.
- Commands: `SetFunction` (replaces `AssignIo` / `RemoveIoAssignment`), `PlaceFunction` (drawing a symbol first makes a
  device with no part and one function of the symbol's block; its "20 A" is a function value), `AddFunction`,
  `RemoveFunction`. Invariant 2 accepts a template's alternative.
- Splice, ground point, inline connector (Capital, §3): a device whose functions are connection blocks, one per place
  drawn, points added as wires land; `DevicePins` gives a device with no part the points of its functions.
- Their readers move with them, so the build stays green: `IoList`, `Pinout`, `Networks`, ELEC003 / ELEC004, `PartMatch`'s
  channel match and the symbol texts read `DeviceIo` (channel = function, limits = values).
- `DeviceProperties` / `DeviceIo` are the readers (architecture test: no `Device.Values`, `DeviceFunction.Values` or
  `PartFunction.Values` read elsewhere).
- **Done when** no code names a stand-in or `PinDef.Io` (architecture test), the samples draw as before and the suite
  passes.

### P7 — Engine and Canvas by function block
- Net builder and every link reader: `DevicePins.Links` = the blocks' links through the points plus the part's bridges;
  `FunctionPlacements.KindOf` goes (the block says coil / contact and `main`).
- `PartMatch` matches functions by type, then order (the `Fits` rule of CR-37 becomes "every function of the device has
  a function of the same type in the part, with points to spare").
- DRC rules read `DevicePins` and blocks (DATA006 by function; a new info rule "device with no part"; a repair
  rule "the part has a function the device lacks"); ELEC005 reads the fuse block's rating.
- Cross-references and the contact image read `main` from the block; BOM from `Device.Parts` with quantities, devices with
  no part listed apart.
- Canvas: `SymbolResolver` draws a function (the placed symbol's choice, the part function's symbol, the block's first
  symbol in the active set, else the box of its points); texts through `DeviceProperties`.
- **Done when** the Engine and Canvas suites pass with the same outputs on the samples.

**Built 2026-12-13.** `FunctionPlacement` carries `Type`, `Alternatives` and `IsMain`; `FunctionKinds.Of` reads the block's
links (KindOf over the part's pin links is gone); `CanHold` gives each placed piece a role of its block, an alternative, or a
changeover for an NO / NC, and the product group no longer decides `Fits`; `PartMatch` chooses roles by block for every
device; the contact image's coils are the main pieces. DRC: DATA008 (Info, device with no part, connection devices
excepted), DATA009 (Warning, a part function the device lacks); ELEC005 reads every device through `TryBody` and rates a fuse
by its block's value. BOM: every `Device.Parts` entry with its quantity; devices with no part after the parts, one row per
block and value. `SymbolResolver`: a chosen symbol that no longer resolves falls back to the part function's / block's
symbol. dcad has no symbol sets yet, so "the active set" is the project's copies, then the catalog's order. DATA006 already
reads pieces by function.

### P8 — Schematic module
- Devices navigator: device ▸ functions (placed / unplaced, by type), *Add function…*, *Assign part…* for one or many
  devices (one dialog; the Change part dialog becomes its one-device case with the pin table).
- Insert dialog: the Symbol tab lists by function type, then symbol; the Part tab by product group.
- New device: with a part, or with no part (tag, functions, values).
- Properties: a device's technical values (its own, else the part's, shown as inherited) and its parts with quantities
  (one part on screen in P; the list is ready for accessories).
- Help texts, ribbon items and strings for every new item (CR-28); vi strings.

**Built 2026-12-13.** Devices navigator: a device with no part lists its functions with their type and takes *Add function…*
(asks the block, one `AddFunction`); *Assign part…* (CR-37) is the one dialog for one or many devices. Insert: the Symbol tab
orders by function type, then symbol, and shows the function as a fact; the Part tab groups by product group. New device:
*or no part, made of:* a block (a box with a pin count, an inline connector, a splice / ground point, or any library block)
with its value. Properties: a *Technical data* section, one field per function and block field, the part's value shown
as inherited ("from part") until the device sets its own; a *Parts* line lists every part with its quantity when there
is more than one. No new ribbon items, so no new help texts.

### P9 — Library module: parts management
- Parts page (EPLAN parts management): product-group tree on the left; a part table in the middle with the group's
  fields as columns, edited in place, many rows at once (paste, fill down, find / replace in a column); the selected
  part's detail on the right with tabs by kind - General, Technical data, Functions and connection points, Harness
  (housing / terminal / seal / wire / cable), Mechanical, Free properties.
- *New part* asks the group (its starting functions and pins fill in), *Copy from…*, *Import* / *Export* (CSV built in,
  xlsx through `Dcad.Plugins.Excel`), with a preview of what changes.
- Symbols are edited on their own (the editor shows the function type, checks pins against it, says "used by N parts");
  the part editor has **no drawing canvas** (a preview only). Copy-on-write drawings, the box generator inside the
  editor and the drawing cards go.
- Function types and product groups: two simple table editors (company libraries add their own).
- Sdk `IPartSectionContribution`: the editor's sections are a contribution list, so a plugin adds a section for its kind.

**Built 2026-12-13.** Library ▸ Parts (`PARTS`, SR-LIB-14, document kind `library.parts`): the product-group tree, the
group's parts as a table (`Parts/Table`: `PartColumns` from the group's fields, `PartTable` - one cell, a pasted block,
fill down, replace in a column, each all or nothing), detail tabs as Sdk `IPartSectionContribution`s (`Dcad.Sdk.Library`,
`IPluginRegistry.PartSections`; built-in General, Technical data, Functions and pins, Harness, Mechanical, Free); *New
part* from the group (Core `ProductGroups.NewPart`), *Copy*, *Delete*, CSV *Import* with a preview (new / changed / same /
error rows, `PartCsv`) and *Export* through every `IReportRenderer` (so xlsx with `Dcad.Plugins.Excel`). Edits go to the
part's own user library, else the first writable one. Product groups and function types of a user library are two table
pages (`PRODUCTGROUPS` / `FUNCTIONTYPES`, SR-LIB-15/16, `Parts/Vocabulary`; `ILibraryService.ProductGroupsOf` /
`SaveProductGroups` / `FunctionTypesOf` / `SaveFunctionTypes`). The symbol mode shows its function type and "N parts:
…"; the editor checks every function against its type (`FunctionTypeChecks`, warnings). Not done here: xlsx *import*
(CSV only; export reaches xlsx); the `parts-management.html` mockup was not drawn (the page follows the EPLAN layout this
section names). Moved to P10's deletion list: the part editor's drawing canvas, copy-on-write drawings, the box
generator and drawing cards - the editor still has them until then.

### P10 — clean-up and gate
- Delete everything P superseded (one list in the slice's commit) - with P9's leftovers: the part editor's drawing
  canvas, copy-on-write drawings, the box generator inside the editor and the drawing cards; `docs/04-domain-model.md`, `docs/05-file-format.md`,
  glossary, CLAUDE.md; ADR 0018…0021 marked superseded where they are.
- Scenario test: `machine-24v` rebuilt through the view models only (as `HeadlampScenarioTests`), symbol-first and
  part-first.
- Full suite, `dotnet format`, architecture tests; the owner's run and gate in `acceptance.md`.

**Built 2026-12-13.** Deleted (one list per commit): the part editor's drawing - its canvas is a preview of the symbols
its functions are drawn by and *Edit the symbol* opens the symbol editor (`EDITSYMBOL`); copy on write, own drawings,
*Draw new function*, *Edit a copy for this part*, *Generate box drawing* (`BoxDrawing`), the pins-to-box actions, moving
a pin between drawings (`PinEdits.PlaceExistingPin`, `PinDrag`), drawing cards' copy / shared actions, the Draw tab in
part mode (CE-DRAWNEW, CE-BOX), 26 + 1 unused strings. Docs: `04-domain-model.md` §2, glossary, CLAUDE.md, the component
editor spec (a superseded note), ADR 0018…0021 headers, the README's ADR table. Scenario: `MachineScenarioTests`.
Left on purpose: symbol mode still edits through the shared `ComponentDraft` (a symbol and a stand-in part) - a
symbol-only draft would be a rewrite, not a deletion; the New component gallery (`PartStarts`, component types) beside
*New part* from a product group on the Parts page - which one stays is the owner's call at the gate; the class names
`AttributeDef` / `PartAttributes` / `AttributeDefsFile` (renamed with a part editor rewrite).

### P11 — rebuild the library, one part at a time
- Through the new Parts page: first the groups the samples need (relay mini / micro, blade fuse, lamp, battery, switch,
  ECU, connector housing, wire FLRY), then the rest of the old list as the owner asks. Each part: its group's fields
  filled, functions and pins checked against a datasheet, placed on a test page, its BOM row read - then the next.

## 3. Risks and how they are checked

| Risk | Check |
|---|---|
| The swap breaks drawings in ways tests do not see | Scene snapshots of every page of both samples before P4, compared after P4, P5 and P7 |
| A model change loses data (Ext, notes, I/O assignments) | Round-trip test of every entity kind; ADR 0013 test on Ext |
| A slice grows too big to review | P1 and P5 are split by layer (Core → IO → Engine → Canvas → modules) into commits that each pass |
| Old projects stop opening | Accepted by the owner; an old project is refused on open with a message, never half-read |
| Matching by type finds less than matching by symbol did | `PartMatch` tests are written first from the current cases (`ChangePartAndStatusTests`, `AssignPartTests`) |

## 4. Not in P

Several parts per device on screen (data only), macros with value sets, part lifecycle (CR-13 §1, still deferred), the
harness views' representations (REP-01, a later `SymbolInstance.View`), a data portal or online part source.
