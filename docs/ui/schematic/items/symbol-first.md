> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **S2b** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md) · Decisions: [CR-07, CR-08](../../decisions.md#4-change-requests), [ADR 0019](../../../adr/0019-library-sources-editing-and-templates.md)

# 15 — Symbol-first drawing: Symbols tab, template parts, values, assigning a part

> **Withdrawn in part (ADR 0023 §3, CR-38 note P6 c4, 2026-12-12).** Template parts, `DerivedFrom`, `DefaultFor` and
> `PartTemplates` (SF-03 step 1-2, SF-04's derived parts, SF-05, the template rows of §D) are gone: a symbol drawn first
> makes a **device with no part** and one function of the symbol's block; its value is a value of that function (the
> block's first number field), read through Core `DeviceProperties`; a part is assigned later by Change part / Assign part.
> The Symbols tab, the Tool tab and joining stay as written here, read with that model.

**Goal.** A user draws a circuit from symbols alone (fuse, relay, lamp, switch), gives a value where one matters
("20 A"), and names the real part later, or never. Every device made this way is as correct as one made from a
catalog part: it has internal links, pin ratings, a category and a tag prefix.

**State (2026-11-10).** Step S2 built a Symbols tab, `GenericPartFactory` and a *Rating* field with no written items.
What stays, what changes:

| S2 as built | S2b |
|---|---|
| Symbols tab: search, category combo, list, hover preview, click = in hand, drag | kept; list rows and filters as SF-01 |
| A free *Rating* text box above the list | removed; the value is a tool option and a device property (SF-04) |
| Category guessed from the symbol's id (`InferCategory`) | `LibrarySymbol.Category` (CORE-F1) |
| Part built in code, one port, no links, id `generic/<symbol>-<rating>` | template parts and `PartTemplates.Derive` (SF-03, SF-05); `GenericPartFactory` is deleted |
| A relay coil makes a two-pin relay with no contact | kits and joining a device (SF-06) |
| Properties ▸ *Rating* rebuilds the part when its maker is "Generic" | Properties ▸ *Value* for a part with `DerivedFrom` or a template (SF-04) |
| Labels "Place", "Place Symbol", "New Device..." written in the XAML | `.resx`, en + vi (SF-01) |

---

## A. Symbols tab

### SF-01 Symbols tab (SC-NAV-05)
> **CR-10 (2026-11-14):** the Symbols tab is withdrawn; its rows, search, favourites and recent live on in the
> Symbol selection dialog [DL-09](dialogs.md#dl-09-symbol-selection-dialog-cr-10-step-s3-e2).

**Layout** (left column tab, after Parts; 300 px wide by default, all rows stretch):

```
┌──────────────────────────────────────────┐
│ [🔍 Search symbols…              ] [★] │  row 1: search box · Favourites toggle (28 px)
│ [All categories                      ▾] │  row 2: category combo
├──────────────────────────────────────────┤
│ Recent                                    │  group header, shown when the search box is empty
│ ┌──┐ Fuse                    2 pins   ★ │  row: 40 px high · 32 × 32 px thumbnail ·
│ └──┘ dcad.iec/fuse                       │       name (semi-bold) · pin count · star · id (11 px, 70 %)
│ All                                       │
│ ┌──┐ Battery                 2 pins   ☆ │
│ └──┘ dcad.iec/battery                    │
│ …                                         │
└──────────────────────────────────────────┘
```

**Behaviour.**
- Lists every symbol the project (`LocalSymbols`) and the catalog offer, one row per `SymbolRef`, the project's copy
  first, except symbols with `Palette = false`. Sorted by localized name, then id.
- *Name* = `Names[UI language]`, else `Names["en"]`, else `Description`, else the id's last part.
- *Search*: every space-separated term must be found (case-insensitive) in the name (both languages), the id, the
  description, the category name or a keyword. The filter runs on each keystroke.
- *Category combo*: "All categories" + the categories of the listed symbols (`Category`, else *Generic*), sorted by
  localized name.
- *Favourites toggle*: on = only starred symbols. The star of a row toggles it (`AppSettings.FavoriteSymbols`).
- *Recent* group: the last 8 symbols placed in this project in this session, newest first; not shown while searching.
- Thumbnail: the symbol drawn to fit 32 × 32 px with 2 px padding, 1 px lines, the theme's drawing colours. Hover for
  500 ms: a 240 × 180 px preview with pin ids.
- Single click or Enter on a row, or the row's context menu ▸ *Place*: the symbol is in hand on the active page
  (SF-03). No page open: message `PLACESYM: open a page first.` / `PLACESYM: hãy mở một trang trước.`
- Drag a row onto a page: the placement preview follows; drop places once and the symbol stays in hand (SY-19 rules).
- Double-click = single click (no second action).
- Keys with the list focused: Up / Down move, Enter places, `Ctrl+F` or `/` focuses the search box, Esc in the search
  box clears it, a second Esc returns focus to the page.
- `Y` on a page (command `PLACESYM`, exists) shows the tab with the search box focused and its text selected.

**Context menu of a row** (SC-CTX-11): Place (`Đặt`) · Add to favourites / Remove from favourites
(`Thêm vào yêu thích` / `Bỏ khỏi yêu thích`) · Parts using this symbol… (`Linh kiện dùng ký hiệu này…`, opens the
Library Manager filtered, LB-06; from S3) · Edit symbol (`Sửa ký hiệu`, S5) · Duplicate to My library
(`Nhân bản vào Thư viện của tôi`, S5).

**Strings.** `SymbolsSearch` "Search symbols…" / "Tìm ký hiệu…"; `SymbolsAllCategories` "All categories" / "Mọi nhóm";
`SymbolsRecent` "Recent" / "Gần đây"; `SymbolsAll` "All" / "Tất cả"; `SymbolsPins` "{0} pins" / "{0} chân" (1 →
"1 pin" / "1 chân"); `SymbolsEmpty` "No symbol matches." / "Không có ký hiệu phù hợp."

**Layer.** Schematic module (`Navigation.SymbolsTab*`). **Core.** CORE-F1.
**Tests.** `SymbolsTabTests`: search terms in vi and en, category filter, favourites kept in settings, recent order,
`Palette = false` hidden, the project's copy wins over the catalog's.
**Check.** Type "cầu chì": the fuse symbols are listed; star one; restart; the star is still there.

### SF-02 Symbol metadata (CORE-F1)
Every bundled symbol gets `names` (en, vi), `category`, `keywords` and, where needed, `palette: false`. The
values are in SF-08's table. `LibrarySymbolsTests` adds: every bundled symbol has an `en` and a `vi` name and a category.

## B. What a symbol places

### SF-03 Resolution: symbol → part
When a symbol is taken in hand, the part of the new device is the first that exists:

1. the part that claims the symbol: the part `P` with `P.DefaultFor` containing the `SymbolRef` (moved from the template by ADR 0020; a real part may claim too),
   searched in the project's local parts, then the catalog in source order (LB-01). Two templates of one source
   claiming one symbol is a library issue (reported at load, `LIB_TEMPLATE_CLASH`); the lower `PartId` wins;
2. else the **plain part** of the symbol, `PartTemplates.Plain(symbol)`:
   id `local/<namespace>.<id>` (for `acme.sym/valve`: `local/acme.sym.valve`), manufacturer `Local`, MPN = the symbol's
   id, description = the symbol's English name, category = `symbol.Category` or `generic`, one port `P` of kind
   `connector` with one pin per symbol pin (same ids, no names), no internal links, one `SymbolMap` (role `symbol`,
   identity pin map), provenance source `symbol`.

The role in hand is the template's role whose map names the symbol (the first such map). With a value (SF-04) the
part is the derived part (SF-05). The Tool tab's *Part* combo (SF-07) lists every other part that maps the symbol, so
the user can take a catalog part instead without leaving the page.

### SF-04 Value
A template with `ValueAttribute` asks for a value. The value is never required: empty means the template itself.

- **Tool tab** (SC-TOOL-04), while the symbol is in hand: `Value [ 10 ▾] A`: an editable combo with the
  template's `Presets`, the unit as a suffix label. Initial text: the last value placed for this template in this
  session, else empty. `V` on the page focuses it with its text selected; Enter or Tab applies and returns focus to
  the page; Esc restores the previous text and returns focus. The ghost does not change; the tool's prompt shows the
  value: `Click to place F3 (20 A)`.
- **Properties** (SC-PROP-02, section Device): field *Value* (`Giá trị`), shown when the device's part has
  `DerivedFrom` or is a template with `ValueAttribute`. Editing it runs, as one `Transaction` named
  `Set value of F3` (several devices: `Set value of 3 devices`): `AddLocalPart(derived)` when the project lacks it,
  then `ChangeDevicePart(device, derived.Id, identity pin map)`. Empty text goes back to the template. Mixed
  selection shows "(varies)"; devices whose part has no value are skipped. This replaces S2's *Rating* field.
- **On the page**: the second text line of a symbol (SY-14) gets a third choice, *Value* (`Giá trị`), which is the
  default for a device whose part has `DerivedFrom`. It draws the display form (below).
- **F2** on one selected symbol whose device has a value edits the value in place (DP-03).

**Syntax.** After trimming: `^[0-9]+(\.[0-9]+)?[pnuµmkMG]?$`. `µ` is stored as `u`. A leading or trailing unit the user
types is removed when it equals the template's unit, case-insensitive ("20A", "20 a" → `20`; "4.7kΩ" → `4.7k`; "4k7"
is **not** accepted). Invalid: the field shows the error inline, nothing changes:
`'{0}' is not a value. Use a number, optionally with p, n, u, m, k, M or G (4.7k).` /
`'{0}' không phải giá trị. Dùng số, có thể kèm p, n, u, m, k, M hoặc G (4.7k).`

**Display form.** Number, a space, prefix + unit: `20 A`, `4.7 kΩ`, `100 nF`, `55 W`. A unit-less template shows the
value alone.

### SF-05 `PartTemplates` (Core, CORE-F2)
```
static class PartTemplates                      // Dcad.Core.Library
  Part? DefaultFor(SymbolRef symbol, ProjectDocument document, IPartCatalog catalog)   // SF-03 step 1
  Part  Plain(LibrarySymbol symbol)                                                    // SF-03 step 2
  bool  TryNormalizeValue(Part template, string text, out string value, out string error)
  Part  Derive(Part template, string value)     // value already normalized
  string DisplayValue(Part part)                // "" when the part has no value
```
`Derive` — precondition: `template.Template?.ValueAttribute` is set and `value` is normalized (else
`ArgumentException`). Result, field by field:

| Field | Value |
|---|---|
| `Id` | `<template manufacturer>/<template mpn>_<slug>`; slug = the value with `M` → `mega`, `G` → `giga`, then lower-cased (`4.7k` → `4.7k`, `1M` → `1mega`) |
| `Manufacturer`, `Category`, `Ports` (ids, kinds, pin ids, names), `InternalLinks`, `Symbols`, `SymbolMaps`, `TagPrefix`, `Housing`…`Mechanical`, `Ext` | the template's |
| `Mpn` | `<template mpn>_<slug>` |
| `Description` | `<template description> <display value>` ("Blade fuse 20 A") |
| `Attributes` | the template's + `[ValueAttribute] = value` |
| `PinDef.MaxCurrentA` (every pin) | the number, when `PinRating` and the unit is `A` and the value has no prefix; else the template's |
| `Template` | null |
| `DerivedFrom` | the template's id |
| `Provenance` | `Source = "template"`, licence = the template's |
| `Revision`, `Completeness` | the template's |

`Derive` is deterministic: equal inputs give equal parts. A part with the derived id that is **not** equal to the
derived part and has another `DerivedFrom` (or none) blocks the placement:
`{0} exists and is not derived from {1}.` / `{0} đã có và không được tạo từ {1}.`

**Tests.** `PartTemplatesTests`: the table above for a fuse at `20`; slugs `4.7k`, `1M`, `100n`; `PinRating` off;
normalization (accepted, rejected, unit stripped); `Plain` for a three-pin symbol passes `PartValidator`; a derived
part passes `PartValidator` and `DocumentValidator` when added.

### SF-06 Kits: devices with several symbols
A template may map several roles (a relay: `coil`, `contact`). Taking one of its symbols in hand:

- Tool tab ▸ *Device* combo: `(new) K3` and every device of the project that has **a role not placed yet whose map
  names this symbol**, as `K1 · contact`. Initial choice: the device this editor placed last, when it is in the list;
  else `(new)`.
- With an existing device chosen, a click runs `PlaceSymbol` for that role (device source of the G1 table in
  [symbols-devices.md §E](symbols-devices.md#e-place-symbol-tool-g1)) and the tool goes back to `(new)`.
- With `(new)`, a click runs the part-source row of that table (`AddLocalPart` when needed + `AddDevice` +
  `PlaceSymbol`, one `Transaction` "Place K3").
- Tool tab ▸ *Then place remaining symbols* (`Đặt tiếp các ký hiệu còn lại`, default **on**, kept in
  `AppSettings.PlaceRemainingSymbols`): after a new device with more roles is placed, the next role not placed is in
  hand at once (prompt `Click to place K3 · contact`); Tab changes among the remaining roles; when none is left, or
  on Esc, the original symbol is in hand again for the next new device. A second Esc leaves the tool.

**Acceptance.** Given an empty page, when the user takes *Relay coil*, clicks, then clicks again, then presses Esc
twice, then K1 exists with part `generic/micro-relay-5pin`, its coil and its changeover contact are placed, and two
undos remove the contact, then the device.

### SF-07 Assigning the real part
- Tool tab ▸ *Part* combo while a symbol is in hand: first `(generic) <template name>`, then every part of the
  project and the catalog with a `SymbolMap` naming this symbol, as `<mpn> · <manufacturer>`, sorted by MPN; choosing
  one puts that part in hand (part source, SY-19) with the role that maps the symbol.
- A placed device: Properties ▸ *Part* has a button `Assign part…` (`Gán linh kiện…`) and the symbol's context menu
  the same entry; both run `CHANGEPART` (exists, SR-DEV-03). The dialog's part list opens filtered to *Compatible*:
  same category and at least as many pins. Its pin map is pre-filled by pin id, then by position. This is the existing
  Change part dialog; only the entry points, the label and the initial filter are new.
- A device whose part is a template, a derived part or a plain part is **generic**: the Design tab and the Devices
  table show `◇` before its part and the tooltip `No real part assigned` / `Chưa gán linh kiện thật`; the Design tab's
  filter list gets *No real part* (`Chưa gán linh kiện`). The command `GENERICPARTS` selects them all (Check tab,
  SR-CHECK-11).

## C. Library content

### SF-08 Bundled templates and symbol metadata
New or changed files under `library/parts/generic/` and `library/symbols/dcad.iec/` (golden files; update with
`DCAD_UPDATE_GOLDEN=1`). Every template has `manufacturer: "Generic"`, one port `P`, pins with the symbol's pin ids,
one `SymbolMap` (role `symbol`, identity pin map) unless the row says otherwise, `completeness` as `PartValidator`
computes, licence CC-BY-SA-4.0. *Links* are `InternalLinks` (`a-b kind`).

| Symbol (`dcad.iec/…`) | en · vi name | Category | Template `generic/…` | Tag prefix | Port kind | Links | Value: attribute, unit, presets (`pinRating`) |
|---|---|---|---|---|---|---|---|
| fuse | Fuse · Cầu chì | fuse | fuse-blade | — (F) | blade | 1-2 fuse | ratingA, A, 3 5 7.5 10 15 20 25 30 40 (yes) |
| fusible-link | Fusible link · Cầu chì dây | fuse | fusible-link | — | stud | 1-2 fuse | ratingA, A, 30 40 50 60 80 100 120 (yes) |
| circuit-breaker | Circuit breaker · Aptomat | fuse | circuit-breaker | — | blade | 1-2 fuse | ratingA, A, 5 10 15 20 25 30 (yes) |
| resistor | Resistor · Điện trở | generic | resistor | R | solder | 1-2 load | resistance, Ω, 120 330 1k 2.2k 4.7k 10k |
| potentiometer | Potentiometer · Biến trở | generic | potentiometer | R | solder | 1-3 load | resistance, Ω, 1k 5k 10k |
| capacitor | Capacitor · Tụ điện | generic | capacitor | C | solder | — | capacitance, F, 100n 1u 10u 100u 470u |
| diode | Diode · Đi-ốt | generic | diode | V | solder | A-K other | — |
| diode-zener | Zener diode · Đi-ốt Zener | generic | diode-zener | V | solder | A-K other | voltage, V, 5.1 12 16 24 |
| led | LED · Đèn LED | lamp | led | P | solder | A-K load | — |
| lamp | Lamp · Bóng đèn | lamp | lamp | — (E) | connector | 1-2 load | powerW, W, 5 10 21 55 60 |
| motor | Motor · Động cơ | motor | motor | — (M) | connector | 1-2 load | — |
| starter-motor | Starter motor · Máy khởi động | motor | starter-motor | — | stud | 30-31 load, 50-31 coil | — |
| alternator | Alternator · Máy phát | generic | alternator | G | stud | — | — |
| heater | Heater · Bộ sấy | actuator | heater | E | connector | 1-2 load | powerW, W, 100 200 400 |
| horn | Horn · Còi | actuator | horn | P | connector | 1-2 load | — |
| speaker | Speaker · Loa | actuator | speaker | P | connector | 1-2 load | — |
| solenoid | Solenoid · Van điện từ | actuator | solenoid | — (M) | connector | 1-2 load | — |
| battery | Battery · Ắc quy | battery | battery | — (G) | stud | — | voltage, V, 12 24 |
| battery-multicell | Battery, several cells · Ắc quy nhiều ngăn | battery | battery-multicell | — | stud | — | voltage, V, 12 24 48 |
| switch-toggle | Toggle switch · Công tắc gạt | switch | switch-toggle | — (S) | connector | 1-2 contactNO | — |
| push-button | Push button · Nút nhấn | switch | push-button | — | connector | 1-2 contactNO | — |
| emergency-stop | Emergency stop · Nút dừng khẩn | switch | emergency-stop | — | connector | 11-12 contactNC | — |
| switch-ignition | Ignition switch · Khoá điện | switch | switch-ignition | — | connector | 30-ACC, 30-15, 30-50 contactNO | — |
| switch-rotary | Rotary switch · Công tắc xoay | switch | switch-rotary | — | connector | C-1, C-2, C-3 contactNO | — |
| sensor-2wire | Sensor, 2 wires · Cảm biến 2 dây | sensor | sensor-2wire | — (B) | connector | 1-2 other | — |
| sensor-3wire | Sensor, 3 wires · Cảm biến 3 dây | sensor | sensor-3wire | — | connector | — | — |
| sensor-temperature | Temperature sensor · Cảm biến nhiệt độ | sensor | sensor-temperature | — | connector | 1-2 other | — |
| sensor-pressure | Pressure sensor · Cảm biến áp suất | sensor | sensor-pressure | — | connector | — | — |
| hall-sensor | Hall sensor · Cảm biến Hall | sensor | hall-sensor | — | connector | — | — |
| mosfet-n · mosfet-p | N-MOSFET · P-MOSFET (same in vi) | generic | mosfet-n · mosfet-p | Q | solder | — | — |
| transistor-npn · transistor-pnp | NPN transistor · PNP transistor / Transistor NPN · PNP | generic | transistor-npn · transistor-pnp | Q | solder | — | — |
| termination-resistor | Termination resistor · Điện trở đầu cuối | generic | *existing* `can-terminator-120r`: add `defaultFor` and, if it has none, a map to this symbol | R | as is | as is | — |
| relay-coil, contact-changeover | Relay coil · Cuộn rơ-le; Changeover contact · Tiếp điểm chuyển mạch | relay | *existing* `micro-relay-5pin`: add `defaultFor: [relay-coil, contact-changeover]` | — (K) | as is | as is | — |
| contact-no | NO contact · Tiếp điểm thường mở | relay | relay-spst-no: pins 30 85 86 87; maps `coil` → relay-coil (A1←86, A2←85), `contact` → contact-no (13←30, 14←87); `defaultFor: [contact-no]` | — | blade | 85-86 coil, 30-87 contactNO | — |
| contact-nc | NC contact · Tiếp điểm thường đóng | relay | relay-spst-nc: pins 30 85 86 87a; `contact` → contact-nc (21←30, 22←87a); `defaultFor: [contact-nc]` | — | blade | 85-86 coil, 30-87a contactNC | — |
| (none: placed from the Parts tab or Assign part, MD-07) | — | relay / switch | `relay-2co`, `relay-4co`, `relay-2no` (coil 85-86; contact-1 30-87a-87 or 30-87, then IEC 21-22-24, 31-32-34, 41-42-44 / 23-24), `switch-2pole` (pole-1 11-12, pole-2 21-22); roles numbered by D-49; no `defaultFor` | — | blade | — | — |
| ground-chassis, ground-earth, ground-signal | Chassis ground · Mass thân xe; Earth · Nối đất; Signal ground · Mass tín hiệu | ground-point | none; `palette: false` (placed by GROUND; choosing the drawing is DP-12) | | | | |
| connector-pin, connector-socket, terminal, can-node | Connector pin · Chân giắc; Connector socket · Lỗ giắc; Terminal · Đầu cốt; CAN node · Nút CAN | inline-connector, inline-connector, terminal, controller | none; `palette: false` | | | | |

Keywords (en and vi words a user may type that are not in the name): fuse `protection bảo vệ`; lamp `bulb light đèn`;
battery `accu bình`; relay-coil `relay rơ-le rơle`; switch-toggle `switch công tắc`; motor `mô tơ`; horn `kèn`;
resistor `R`; capacitor `C tụ`; diode `D`; the others none.

**Tests.** `LibraryTemplatesTests` (IO.Project.Tests): every row resolves through `PartTemplates.DefaultFor`; every
template and one derived part per valued template pass `PartValidator`; no two templates claim one symbol; a fuse made
from `fuse-blade` at 20 has `ratingA = 20`, both pins at 20 A and a fuse link (so ELEC005 sees it).

### SF-09 Tag prefix (CORE-F3)
`DeviceTagSuggester.Suggest(part, tags)`: the prefix is `part.TagPrefix` when set, else the category's (today's
table), else `A`. Every caller that passes a category passes the part. **Tests.** A resistor template gives `R1`,
`R2`; a fuse still gives `F1`.

### SF-10 Removal of the S2 code paths
Deleted with their tests: `GenericPartFactory`, `SymbolItem.Category` through `InferCategory`, the *Rating* box of
`SymbolsTabView`, `PropertiesViewModel.ReadRating` / `UpdateRating`, the part building inside
`SheetEditorViewModel.UsePlaceSymbol` (it calls `PartTemplates`). `GenericPartFactoryTests` becomes
`PartTemplatesTests`. `SymbolsTabTests` is updated to the items above.

## D. Acceptance (S2b)

| Given | When | Then |
|---|---|---|
| a new project, page 1 open | `Y`, type "fuse", Enter, `V`, type `20`, Enter, click twice, Esc | F1 and F2 exist with part `generic/fuse-blade_20`, each shows "20 A" under its tag; DRC ELEC005 uses 20 A |
| F1 selected | Properties ▸ Value = `15` | F1's part is `generic/fuse-blade_15`, one undo step "Set value of F1"; F2 is unchanged |
| the page | take *Relay coil*, click, click | K1 has coil and contact placed (SF-06) |
| K1 selected | *Assign part…*, choose a catalog relay, OK | K1's part is the catalog relay; wires stay; the `◇` mark is gone |
| a symbol of a user library with no template | click it, click the page | a device with part `local/<ns>.<id>`, one pin per symbol pin |
| UI language vi | open the Symbols tab | names, category names, prompts and messages are Vietnamese |
