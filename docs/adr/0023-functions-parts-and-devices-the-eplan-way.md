# ADR 0023 — Functions, parts and devices, the EPLAN way

- Status: Accepted (2026-12-05, owner: "4 điểm trên như bạn đề xuất. Hãy triển khai làm … có thể bỏ hết các linh kiện,
  device trong thư viện, ta bắt đầu xây dựng lại từ đầu, từng cái một, chậm mà chắc chắn").
- Proposed 2026-12-05. Raised by the owner: "the part side of dcad may get tangled in the future"; "OK, do it as
  EPLAN does - plan the change in detail from Core outwards; reach professional part management that stays flexible and
  easy to extend; the data structure may be redesigned, even the whole Core; the goal is a clean app that is easy to extend".
- Owner's choices on the four open points (2026-12-05): the part editor has no drawing canvas; several parts per device in
  the data now, on screen later; a function is placed once on the schematic; trial projects are not converted.
- Supersedes: ADR 0018 §Pin maps (`Part.SymbolMaps`), ADR 0019 §Templates (template and derived parts), ADR 0020 §1 (a part
  draws through its role map), ADR 0021 (three kinds of symbol instance), CR-13 §2 (families), the part-own drawings of
  CR-14 / CR-16 (D-82…D-90 as far as a part holds drawings). Keeps: ADR 0012 (project copies of library items), ADR 0013
  (extension data is never dropped), ADR 0015 (ECU I/O and networks in Core), CR-04 (format version 1, changed in place).
- Plan: [docs/ui/parts-work-plan.md](../ui/parts-work-plan.md) (step P, slices P0…P11). UI: CR-38 in
  [docs/ui/decisions.md](../ui/decisions.md).

## Context

Read in the code on 2026-12-05.

1. **"Part" means five things.** One record, `Core.Library.Part`, stands for a part a maker sells (`ref/relay-mini-12v-co-40a`),
   a template with a value (`generic/fuse-blade`, `Part.Template`), a part derived from a template while drawing
   (`DerivedFrom`), the plain part made when a symbol is placed (`Provenance.Source = "symbol"`) and five parts built into the
   code (`BuiltInParts`: splice, ground point, inline connector, generic two-pin, generic device with `Device.DynamicPinCount`).
   The four stand-ins exist only because **a device's pins come from its part** (`PinRef` → `Part.Ports`): a device with no
   part would have no pins, so one is invented. `PartTemplates.IsGeneric` tests three flags; 23 source files ask which kind a
   part is.
2. **One record carries everything.** A relay, a wire type, a housing, a terminal and a cable are all `Part`, told apart by
   `PartCategory.IsDevice` and the optional blocks `Housing`, `Terminal`, `Seal`, `WireType`, `Cable`, `Mechanical`. Values
   live in three places (`Attributes`, `OwnAttributes`, `Ext`); display in two more (`ShownTexts`, `TextStyles`). The
   bundled folder `library/parts/generic/` mixes templates, near-real parts, wire types, housings and I/O blocks.
3. **What a symbol means is not data.** A part's roles are free strings (`"symbol"` 75 times, `"coil"`, `"contact-2"` …);
   that a role is a coil or a changeover contact is known only from the symbol it maps to. Matching a part to drawn pieces
   (`PartMatch`, `DeviceFunctions.CanHold`) works it out again from the symbols.
4. **A placed symbol is one of three kinds** (ADR 0021: role, bound, generated with `PinSubset`), each with its own fields,
   and a part may draw a role with a library symbol, an own drawing (copy on write in the component editor) or the
   generated box.

EPLAN Electric P8 keeps these apart:

| EPLAN | What it is |
|---|---|
| Symbol | A drawing with connection points, tied to a **function definition** ("coil, 2 points", "N/O contact"). No maker. |
| Function | One placed piece in a project, with the device tag (BMK). Same tag = same device; one main function, the others auxiliary. |
| Device | The functions of one tag, **with or without a part** - a device with no part is complete and valid. |
| Part (article) | Parts management: maker, numbers, **product group** (which decides the form and its technical data), technical data, free properties, **function templates** (the functions the part has, with the maker's pin names), mounting data, accessories. No drawing. |
| Device ↔ parts | A device may list several parts (relay + socket + diode module, with quantities). |
| Macro | A reusable group of symbols and parts, with value sets. |

EPLAN has no part families: twenty relay variants are twenty articles, filled by the maker (Data Portal), by copy, or by
import. The owner chose this (2026-12-05: "OK làm như EPLAN"), with table editing of many parts at once in place of families.

## Decision

### 1. Vocabulary - one word, one thing

| Code | UI en | UI vi | Is |
|---|---|---|---|
| `FunctionDefinition` | Function type | Loại chức năng | What a piece *means*: its connection points, their default names, how they are linked. Library data. |
| `LibrarySymbol` | Symbol | Ký hiệu | How a function type is *drawn*. Library data. |
| `ProductGroup` | Product group | Nhóm linh kiện | A class of parts: its kind, tag prefix, technical-data fields. Library data. |
| `Part` | Part | Linh kiện | A thing that is bought. Library data, copied into the project when used (ADR 0012). |
| `Device` | Device | Thiết bị | One tagged thing in the project: its functions, its parts (none, one or several), its values. |
| `DeviceFunction` | Function | Chức năng | One piece of a device: a function type and the device pins it uses. Stored on the device. |
| `SymbolInstance` | Symbol (placed) | Ký hiệu (đã đặt) | Draws one function on a page. |

`PartCategory` is renamed `ProductGroup`; "role" leaves the vocabulary.

### 2. Library data

**Function types** - `library/functions/<namespace>.json`:

```jsonc
{ "id": "dcad/contact-co", "names": { "en": "Changeover contact", "vi": "Tiếp điểm đảo" },
  "group": "contact",                       // for lists and filters
  "points": ["11", "12", "14"],             // ordered connection points with default names
  "links": [{ "a": 0, "b": 1, "kind": "normallyClosed" }, { "a": 0, "b": 2, "kind": "normallyOpen" }],
  "main": false }                           // a coil is main; contacts are auxiliary
{ "id": "dcad/splice", "points": { "min": 2 }, "links": "all" }        // dynamic: any count (named 1..n), all shorted
{ "id": "dcad/black-box", "points": { "min": 1 }, "links": "none" }    // an ECU, a connector, anything drawn as a box
{ "id": "dcad/io-do-hs", "points": ["OUT"], "io": "do.hs" }           // an I/O channel (ADR 0015)
```

Built-in types replace `BuiltInParts`, `DynamicLinkRule`, the I/O kind on symbols and the free role strings. Plugins add
types as library data (a namespace of their own); the code tests a type id only for the few Core needs (`dcad/splice`,
`dcad/ground-point`, `dcad/inline-connector`, `dcad/black-box`), named once in `FunctionTypes`.

**Symbols** - unchanged files plus `"function": "dcad/contact-co"`; its pin ids are the type's point names - **matched by
name, not order** (P2: points may be optional, an alternator's D+); a symbol whose pins the type does not accept is a library
error. `category` and the pin `ioKind` come from the type and are dropped (P5; an I/O block keeps a kind per point). Any symbol of the same type can replace another (IEC ↔ another standard) with no part touched.

**Product groups** - `library/product-groups.json`:

```jsonc
{ "id": "electrical/relays", "names": { … }, "tagPrefix": "K",            // kind "device" from "electrical"
  "properties": ["coilVoltage", "contactRating", "contactForm"],   // technical-data fields shown and checked
  "functions": ["dcad/coil", "dcad/contact-co"] }                   // what a new part of the group starts with
{ "id": "electrical/relays/mini", … }                                // its parent is the path less its last segment
{ "id": "electrical/conductors/wire", "kind": "wire", "properties": ["csa", "insulation", "temperatureClass"] }
```

`kind` is the open value deciding which sections a part has: `device`, `housing`, `terminal`, `seal`, `wire`, `cable`,
`accessory`; plugins add kinds (a panel plugin: `enclosure`). The property ids are `attribute-defs.json` definitions
(renamed `properties.json`), each with its quantity (CR-19).

**The group tree** (owner, 2026-12-05). No standard fixes a product tree for vehicle electrics: IEC 81346-2 gives the tag
letters, ECLASS / ETIM classify products for trade, VDA 4964 (KBL) / 4968 (VEC) name the kinds of harness components;
EPLAN ships fixed product groups under top groups (electrical, fluid power, mechanics), Capital fixes component types and
lets each company group its parts. dcad keeps the same two layers - `PartKind` fixed-ish and driving behaviour, the group
tree as data a company extends - with three levels:

1. **Domain** - `electrical/` now; `fluid/hydraulic/`, `fluid/pneumatic/`, `mechanical/` later, each a pack with its own
   groups, function types and symbols (ADR 0014). A pipe or hose between ports needs its own ADR then; nothing in the part
   model changes.
2. **Big groups of `electrical/`**, named after what a user looks for:

   | Id | en | vi | Holds |
   |---|---|---|---|
   | `control` | Control units | Điều khiển | ECUs, controllers, I/O modules, gateways, network nodes |
   | `sensing` | Sensors | Cảm biến | pressure, temperature, speed, position, level, proximity, current, camera |
   | `switches` | Switches & buttons | Công tắc & nút nhấn | ignition, rocker, toggle, rotary, stalk, push, emergency stop, process switches, battery disconnect |
   | `relays` | Relays & contactors | Rơ-le & contactor | micro, mini, power, solid-state, timer, flasher, safety relays, contactors |
   | `protection` | Protection | Bảo vệ | Micro / Mini / ATO / Maxi / bolt-down fuses, fusible links, breakers, e-fuses |
   | `distribution` | Distribution | Phân phối | fuse and relay boxes, PDU / PDM, bus bars |
   | `supply` | Supply | Nguồn | batteries, alternators, DC/DC, inverters, chargers |
   | `loads` | Loads | Phụ tải | lamps, motors, solenoid valves and actuators, heaters, horns and speakers |
   | `display` | Displays | Hiển thị | clusters, displays, indicators, radio, antenna |
   | `electronic` | Electronic components | Điện tử rời | resistors, capacitors, diodes, transistors, suppressors |
   | `connection` | Connection devices | Thiết bị nối | splices, ground points, inline connectors, terminal blocks, studs |
   | `conductors` | Wires & cables | Dây & cáp | single wires (FLRY …), multicore, twisted pair, shielded, Ethernet, coax - used by the schematic now |
   | `harness` | Harness components | Vật tư bó dây | housings, terminals, seals, plugs, protection, locks, sockets - kept empty until the Harness module (U4) |

   A later `high-voltage` group (HV battery, BMS, HV cable, HVIL connectors) is a fourteenth big group.
3. **Detailed groups** (`electrical/relays/mini`, `electrical/protection/fuse-ato`), where the tag letter is set (IEC
   81346-2: a relay K, a contactor Q).

Group ids are paths of any depth (`ProductGroupId`, which replaced `PartCategory` in P4); a group's parent is its path less the
last segment, so there is no `parent` field and no parent loop. A part's kind is told by its harness section (none = a device),
which the validator checks against its group's kind; a group's name in any language is library data (`ProductGroups.NameOf`,
the Sdk's `CategoryNames`). `electrical/other` holds the parts no group fits yet.
Optional `eclass` / `etim` codes on a group or a part are allowed for exchange with makers. `PartKind` follows the VEC
component types where they matter (`housing`, `terminal`, `seal`, `plug`, `wire`, `cable`, `accessory`).

**Parts** - one record, sections by kind:

```jsonc
{ "id": "ref/relay-mini-12v-co-40a", "manufacturer": "…", "partNumber": "…", "typeNumber": "…",
  "description": "…", "group": "electrical/relays/mini",
  "properties": { "coilVoltage": "12", "contactRating": "40;30" },   // base-unit numbers (CR-19); the group's fields
  "freeProperties": [ …AttributeDef… ],                              // the part's own extra fields (was OwnAttributes)
  "connectionPoints": [ { "port": "P", "kind": "blade", "pins": [ { "id": "30", "name": "Common", "maxCurrentA": 40 }, … ] } ],
  "functions": [                                                     // EPLAN's function templates (was symbolMaps)
    { "id": "coil", "type": "dcad/coil", "points": [ { "point": "A1", "port": "P", "pin": "86" }, … ],
      "symbol": "dcad.iec/relay-coil" },
    { "id": "contact", "type": "dcad/contact-co", "points": [ { "point": "11", "port": "P", "pin": "30" }, … ],
      "symbol": "dcad.iec/contact-changeover" } ],    // points: the type's point name → the part's pin
  "internalLinks": [ … ],                                            // part-level bridges beyond the function types' links
  "harness": { "housing": { … } | "terminal": { … } | "seal": { … } | "wire": { … } | "cable": { … } },
  "mechanical": { … }, "display": { "shownTexts": [ … ], "textStyles": { … } },
  "revision": 3, "completeness": "complete", "ext": { … } }
```

Removed from `Part`: `Template`, `DerivedFrom`, `DefaultFor`, `DynamicLinks`, `SymbolMaps`, `Attributes` + `OwnAttributes`
(→ `properties` + `freeProperties`), `Provenance` for stand-ins (kept only as import origin). A part has **no drawing**: a
function is drawn by `function.symbol` when given (an ECU's own library symbol, `palette: false`, ADR 0020 §1), else by
the first symbol of its type in the active symbol set, else by the generated box.

### 3. Project data

```text
Device       Id, Tag, Description, Location, ParentId, VariantExpr,
             Parts: [ { PartId, Quantity } ]            // empty = no part yet; the first is the main part
             Functions: { FunctionId → DeviceFunction }
             Values: { property → value }               // a device's own technical values (a fuse's 20 A before it has a part);
                                                        // read through DeviceProperties, falling back to the main part's
             PinNotes, HarnessConnectors, IoAssignments, Ext
DeviceFunction  Type (FunctionDefinition id), Points: { type point name → LocalPinRef } (optional points may be absent),
                PartFunction (the id in the main part's functions; null without a part)
SymbolInstance  Id, DeviceId, Function (FunctionId), Symbol (SymbolRef, null = generated box),
                Position, Rotation, Mirrored, Texts, Ext
```

- **A device's pins** are its main part's connection points when it has a part, else the points of its functions
  (`P.<name>`); one class, `DevicePins`, decides. Wires keep `PinRef(Device, Port, Pin)`.
- **Functions are stored, not derived.** They are created from the part's function templates when a part is given, from
  the symbol's type when a symbol is drawn first, by hand in the Devices navigator, or by an I/O point on an ECU channel.
  An unplaced function is a function with no symbol instance (EPLAN's device navigator).
- Removed: `Device.PartId` (→ `Parts`), `Device.DynamicPinCount` (a dynamic function stores its points),
  `SymbolInstance.SymbolId` / `PinSubset` / `Library` / `Binding` / `Kind`, `SymbolInstanceKind`.
- `LocalParts` / `LocalSymbols` stay (project copies, ADR 0012); `LocalFunctionTypes` and `LocalProductGroups` are added the
  same way so a project opens with no library.

**Invariants** (`DocumentValidator`):
1. A function's points are pins of its device; no pin is in two functions; the count fits the type (fixed or `min`).
2. With a part: every function names a `PartFunction` of the main part with the same type, and its points are that
   template's points. Functions of the part missing on the device are created with the part, so a gap is a repair case
   reported by DRC, not a rejected command.
3. A symbol instance names a function of its device; a function has at most one schematic instance.
4. A symbol's type equals its function's type.
5. Parts listed on a device resolve (project copy or catalog); `Quantity ≥ 1`.

**Owner's decisions on three cases** (2026-12-06, before P5; the agent showed how EPLAN and Capital handle each):
- *A pin used by two functions* (an H4 bulb: high and low filaments share ground 31) - "B, ký hiệu 3 chân": invariant 1 has
  no exception. Such a part has **one** function of a type with all those points (`dcad/lamp-dual`: 56a, 56b, 31), drawn by one
  symbol; `PartValidator` reports a pin in two functions (`PART_FUNCTION_PIN_SHARED`).
- *An ECU channel or a box of some pins the part does not list* - "B, khai báo trong phần tạo linh kiện riêng, với ECU ta nên
  tạo cụ thể cho ECU nào": invariant 2 has no exception. An ECU part is made for one ECU model and lists a function per I/O
  channel drawn on its own (its I/O type and symbol) and a box function per group of pins drawn together (supply,
  connectors); drawing never makes a function the part lacks (a gap is a DRC repair case).
- *A splice or ground point drawn in several places* - "Làm giống Capital": one device appears on several pages and is one node
  electrically. Each place draws one **connection** of the device - a function of the connection type (`dcad/ground-point`,
  `dcad/splice`) with the points of the wires that land there (`GP1` points 1-3 on page 1, points 4-5 on page 2), placed once
  like any function; the type's "all" links short every connection function of the device (P7's net builder), as
  `DynamicPinCount` did.

### 4. One place per question

| Question | Answered only by |
|---|---|
| What is this function type, its points, its links | Core `FunctionTypes` (library + project copies) |
| Which pins does this device have | Core `DevicePins` |
| What is this value of a device or a part, in which unit | Core `DeviceProperties` / `PartProperties` (over `Quantities`) |
| Which kind and sections does this part have | Core `PartKinds` (from the product group) |
| What draws this function | Core `SymbolResolver` (function → symbol → `SymbolDef`) |
| Which part fits these functions, and how pins rename | Engine `PartMatch` (by type, then order) |
| Which functions of a device are placed where | Engine `FunctionPlacements` (derived, cached per snapshot) |

Architecture tests keep it so: no product-group or function-type string literal outside Core's named constants and the
library data; no `dcad/generic*` id anywhere; `Part.ConnectionPoints`, `Device.Functions` and `Part.Properties` are read
outside Core only through the classes above.

### 5. Commands (Core)

`AddDevice` (no part, one part, or functions), `AddFunction`, `RemoveFunction`, `PlaceFunction` (a symbol instance for a
function; with a new function when drawn first), `AssignParts` (replaces `ChangeDevicePart`: function and pin map, wires
re-pinned, one step; also clears the parts), `SetDeviceValues`, `JoinFunctions` (two devices' functions become one device;
replaces `JoinSymbolToDevice`), and the library commands (`AddLocalPart`, `UpdateLocalPart` - which re-syncs the functions
of the devices using the part -, `RemoveLocalPart`, the symbol counterparts) plus `UpdateLocalFunctionType`.

### 6. Files - a fresh library, no conversion

Format version stays 1 and changes in place (CR-04); the app has no migrator and there is **no conversion tool** (owner,
2026-12-05: the library's parts are dropped and rebuilt from scratch, one at a time). The bundled `library/parts/` is
emptied when the part model is swapped (P4); the 59 symbols stay and get their function type. Tests stop depending on the
bundled library before that: they build their parts in code from a shared test kit (P3), and the two samples are built
in code already (`HeadlampSample`, `MachineSample`). Projects saved before P5 no longer open. IO's `LegacyAttributes` /
`LegacySymbolTexts` readers go. The library is then rebuilt part by part through the new Parts page (P11), each part
checked before the next.

### 7. Extending

- New kinds of things to buy, function types, product groups, properties: **library data**, no code.
- A plugin's own sections of a part kind (a panel plugin's enclosure data): its data in `Part.Ext` (ADR 0013), its editor
  through an Sdk `IPartSectionContribution` (the Library module's `PartEditorSections` list becomes one).
- Accessories and several parts per device: in the data now (`Device.Parts` with quantities); on screen later (P keeps one
  part per device in the UI).
- Representations other than the schematic (harness, overview, panel): a later `SymbolInstance.View` and a function type's
  symbol per view, as REP-01 plans; the function stays the unit every view draws.

## Consequences

- One stand-in mechanism instead of four: a device with no part is just that, with its functions and values; CR-37's
  *No part* pill becomes literally true.
- Matching, cross-references, contact images and part changes read a function type instead of guessing from symbols.
- The part editor becomes a data form by product group (EPLAN parts management); symbols are edited on their own; a
  part's drawing canvas, copy-on-write drawings and the box generator *inside the part editor* go.
- A large change: Core, IO, Engine, Canvas, both modules, 114 library parts, 59 symbols, two samples and their golden
  files. It is cheaper now than after the library and the harness module grow; the plan slices it so the app builds and
  the suite passes after every slice.
- Projects saved before P5 (the owner's trial projects) no longer open; they are drawn again.
