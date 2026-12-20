> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **S2c** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md) · Decisions: [CR-09](../../decisions.md#4-change-requests), D-49…D-62, [ADR 0020](../../../adr/0020-part-driven-drawing-one-symbol-path.md), [ADR 0021](../../../adr/0021-instance-bound-symbols-for-channels.md)

# 21 — Devices drawn in pieces: functions, the device tree, joining a symbol, the contact image, changing the part

**Goal.** One device (relay K1, a two-pole switch S2, fuse box F, connector X1, ECU A1) is drawn as several symbols on
several pages. The user always sees which pieces of a device are drawn, where they are and which are still free; can
place a free piece from the device or draw a symbol first and say later whose piece it is; and cannot draw the same
piece twice without a warning. Renaming the device renames every piece.

**State (2026-11-13).** What exists and what this file adds:

| Exists | Where | This file |
|---|---|---|
| A part declares its pieces as `SymbolMaps` (roles `coil`, `contact`, …); a role is drawn by one symbol | ADR 0018 | a naming rule for several pieces of one kind, D-49; bundled parts with 2 and 4 contacts (MD-07) |
| A symbol may show a subset of the device's pins (`SymbolInstance.PinSubset`; connectors, ECUs, ground points) | U3.2 | free pins of a split device are listed like free roles (MD-01, MD-02) |
| Tool tab ▸ *Device* lists only roles not yet placed (`K1 · contact`); `PD K1 contact` | SF-06 | unchanged |
| Contact image under a coil `30-87 → 2.4C`, placed contacts only | SY-16 | v2 with spare contacts and the contact kind (MD-04) |
| Cross-reference under a contact pointing back to the coil; jump, Back / Forward, Show all locations | XR-03…07 | unchanged; the device tree jumps the same way (MD-02) |
| Renaming K1 renames every symbol (symbols hold the `DeviceId`, not the tag) | `RenameDeviceTag` | joining by typing a tag (MD-03) |
| A symbol cannot use a pin or role the part lacks (`SYMBOL_PIN_MISSING`, `SYMBOL_DEF_MISSING`) | `DocumentValidator` | unchanged |
| Nothing stops the **same role or pin being drawn twice** (a second `PD K1 contact`; copy / paste makes new devices, so it is not a source) | — | DRC DATA006 (MD-06) |
| A symbol placed from the Symbols tab always makes a new device; it can never be moved to another device | SF-06 | *Join to device* (MD-03) |

---

## A. The decision: how a user draws a device in pieces (D-50)

Two ways are offered; both end in the same model. **Every symbol always belongs to exactly one device** (the model's
invariant stays: no symbol without a device, no "free" symbol state in Core).

1. **Device first** (Capital style). K1 exists (placed coil, or a device made in the Devices table / New Device). The
   Design tab's device tree (MD-02) lists K1's pieces; the user drags or double-clicks a free one onto a page. Also the
   Tool tab *Device* combo (SF-06) and `PD K1 contact-2`.
2. **Symbol first, device later** (EPLAN style). The user takes *NO contact* from the Symbols tab and clicks: a new
   device K4 is made from the contact template (today's behaviour). Later the user joins that symbol to K1 (MD-03): by
   typing `K1` as the symbol's tag, by the context menu *Join to device…*, or by the command `JOIN`. The symbol, its
   wires and its texts go to a free matching piece of K1; K4 is removed when nothing is left on it.

**Why not loose symbols with no device.** A symbol with no device would need a new state in Core, the validator, the
file format, the net builder (its pins have no `PinRef`), DRC and every table; wires drawn to it would be connected to
nothing. A provisional device is already a full, valid device: its wires have real pin references, its nets and DRC
work at once, and joining is one command that moves pin references. The user sees no difference: a contact drawn
first shows a tag (`K4`), and typing `K1` there joins it.

---

## B. Items

### MD-01 Functions of a device (Engine)
**Behaviour.** For one device, `DeviceFunctions.Of(document, catalog, deviceId)` returns its pieces in part order:

| Kind | One entry per | State |
|---|---|---|
| Role | `SymbolMap` of the device's part | *Placed* with every symbol drawing it (sheet, zone, `SymbolInstanceId`) or *Free* |
| Pin group | the part's pins not covered by any role, for a part drawn by subset (connectors, ECU, a part with no `SymbolMaps`) | per pin: *Placed* (the symbols showing it) or *Free* |

Each role entry carries its **contact kind** from the part's internal links between the role's mapped pins
(`ContactNO`, `ContactNC`, both = changeover, `Coil`, else none) and its **pin text** (`13-14`, `30-87-87a`,
`85-86`), in the order the map lists the pins. A role drawn by two symbols is *Placed* with both (DATA006 reports it).
**Layer.** Engine (`Dcad.Engine.Devices.DeviceFunctions`, cached per snapshot like `CrossReferenceCache`). **Core.** none.
**Tests (first).** `DeviceFunctionsTests`: micro relay with coil only → coil placed, contact free with kind
changeover and pins `30-87-87a`; relay 4CO with contacts 1 and 3 placed on two pages → 2 and 4 free; a connector of
12 pins with symbols showing 1–4 and 9–12 → pins 5–8 free; a part with no maps and no symbol → all pins free; the
same role on two symbols → placed twice.

### MD-02 Device tree in the Design tab
**Layout** (Design tab ▸ Devices, existing grouping and filters):
```
▾ K1   micro-relay-5pin · Generic                      ⓘ 1 free
    ⚡ coil        85-86          1.2A
    ⊣⊢ contact-1   30-87-87a      3.4B
    ⊣⊢ contact-2   31-88-88a      — free
▸ X1   connector 12 pin                                 ⓘ 4 pins free
▸ F3   ◇ fuse-blade_20
```
- A device row expands to its functions (MD-01). A device with one role and nothing free shows no expander.
- Placed row: double-click (or Enter) jumps to the symbol (XR-05 path, navigation history); a role drawn on several
  symbols shows one row per symbol.
- Free row (grey, `— free` / `— trống`): double-click or Enter puts it in hand (`PlaceSymbol` for that role, device
  source of SY-18); drag onto a page places it at the drop point. A free pin group row
  (`pins 5-8` / `chân 5-8`) puts in hand a subset symbol with those pins (U3.2 subset placing).
- The device row shows `ⓘ n free` (`ⓘ còn n trống`) when anything is free; the existing filter *Unplaced* becomes
  *Not fully placed* (`Chưa đặt hết`) and keeps devices with any free role (pins of a split connector do not count:
  a connector is often drawn partly on purpose).
- Selecting a placed row selects that symbol (shared selection); selecting a device on a page expands and
  highlights its row.
**Strings.** `DesignFunctionFree` "— free" / "— trống"; `DesignFreeCount` "{0} free" / "còn {0} trống";
`DesignFreePins` "{0} pins free" / "còn {0} chân trống"; `DesignFilterNotFullyPlaced` "Not fully placed" /
"Chưa đặt hết"; `DesignPinRange` "pins {0}" / "chân {0}".
**Layer.** Schematic module (`Navigation.DesignTab*`). **Core.** none.
**Tests.** `DesignTabTests`: K1 with a free contact shows the row and `1 free`; Enter on it arms the place tool with
role `contact-2`; placing it updates the tree to the zone; the filter; a jump selects the symbol.

### MD-03 Join a symbol to a device
**Entry.** (a) Properties ▸ *Tag* of a symbol's device, or the tag text edited on the page, when the typed tag is
another device's tag: the question `K1 exists. Join this symbol to K1? [J]oin / [C]ancel`
(`K1 đã có. Gộp ký hiệu này vào K1? [G]ộp / [H]uỷ`) instead of today's duplicate-tag error; (b) context menu of one
selected symbol ▸ *Join to device…* (`Gộp vào thiết bị…`) → a searchable list of devices that have a matching free
piece; (c) command `JOIN` (alias `JN`): pick the symbol, then type or pick the device.
**Matching piece.** A free role of the target whose map names the same symbol, else one whose symbol is a variant of
it (SR-SYM-05's list: NO, NC, changeover, coil); first free in part order; when several are free the list in (b) shows
`K1 · contact-2`, `K1 · contact-3`, and (a) takes the first (Tab in the question cycles). For a subset symbol of a
split device (connector, ECU): the target's free pins with the same pin ids.
**What it does** (one Core command `JoinSymbolToDevice`, one undo step "Join K4 to K1" / "Gộp K4 vào K1"):
1. The symbol's `DeviceId` becomes the target, its `SymbolId` the matching role.
2. Every wire end on a pin of the old device that this symbol shows moves to the target's pin with the **same symbol
   pin** in the target's map (symbol pin `13` → the target part pin mapped from `13`); a pin with a wire and no
   counterpart refuses the whole join (`JOIN_PIN_MISSING`, "K1 · contact-2 has no pin for 14").
3. Pin notes and I/O assignments of the moved pins follow; text offsets in the symbol's Ext stay.
4. The old device is deleted when it has no symbol left, no wire, no harness connector and no Ext data; otherwise it
   stays (its other symbols keep it). A moved pin that has a cavity assignment on the old device's harness connector
   refuses the join (`JOIN_HARNESS_DATA`, "K4 · 13 is assigned in harness W1; remove it there first"): harness data is
   never moved or dropped silently (ADR 0013, ADR 0020 §5).
5. Refused with a message, nothing changed: no matching free piece (`JOIN_NO_FREE`, "K1 has no free contact"; with
   *Assign part…* offered when K1's part is generic, MD-07), the target is the symbol's own device, a locked symbol
   (`SymbolLock`).
**Layer.** Core command (CORE-F8, test-first), Schematic module (entries). **Tests (first).**
`JoinSymbolToDeviceTests`: K4 (NO contact template) with two wires joins K1's free contact-1, wires end on K1 13-14,
K4 is gone, one undo restores both; no free piece; a wired pin without counterpart; K4 with a second symbol stays;
nets after the join equal nets of the same drawing placed from K1 directly.

### MD-04 Contact image v2 (replaces SY-16's table)
**Layout** under a coil (or any role whose kind is `Coil`; text 2.5 mm, one line per contact role of the part):
```
   K1
  ┤├ 13-14   3.4B
  ┤/├ 21-22  5.2A
  ┤├ 33-34   —
  ┤├ 43-44   —
```
- Every contact role of the part is listed in part order, placed or not; a free one shows `—`. A role drawn twice
  shows both locations. The glyph is the contact kind (NO, NC, changeover) drawn as the small IEC form.
- Project setting *Contact image: show spare contacts* (`Ảnh tiếp điểm: hiện tiếp điểm trống`, default on; PR-03
  cross-reference group). Off = today's placed-only list.
- Double-click a location text jumps there (XR-05). The table moves with the coil and keeps its offset in the coil's
  Ext (like SY-12 texts).
**Layer.** Engine (`CrossReferenceBuilder` reads MD-01), Canvas (render item). **Core.** none (setting in project Ext,
CORE-D1 route).
**Tests.** Canvas snapshot: relay 4CO with contacts 1 and 2 placed; setting off; a contact drawn twice.

### MD-05 Cross-reference from a piece back to its main piece
Exists (XR-03). This file only fixes the rule: the **main piece** of a device is its first role (`coil` for a relay,
the first in part order otherwise); every other piece shows the main piece's location under its tag; the main piece
shows the contact image (MD-04) when it is a coil, else the list of other locations (XR-03).
**Tests.** Existing cross-reference tests plus: the main piece moved to another page updates every piece.

### MD-06 DRC DATA006 Piece drawn twice
**Rule.** A role of a device drawn by more than one symbol, or a pin shown by more than one subset symbol: one
warning per role / pin, subject every symbol involved, `K1 · contact-1 is drawn twice (3.4B, 5.1C)` /
`K1 · contact-1 được vẽ hai lần (3.4B, 5.1C)`. Severity warning (a deliberate repeat for clarity exists in practice;
the user may disable the rule).
**Over the part's capacity** needs no rule: a piece the part lacks cannot be drawn (validator), and the free list
never offers it. What a part change does to a placed role the new part lacks is checked in slice a (read
`ChangeDevicePart`'s sheet follow); if it can leave such a symbol, the change is refused like a wire on a dropped pin.
**Layer.** `Dcad.Plugins.DrcBasic` (`Data006PieceDrawnTwice`), reads MD-01. **Tests (first).** Two symbols on one
role; a connector pin shown twice; a show-all symbol plus a subset symbol of the same pin; none.

### MD-07 Bundled parts with several pieces (D-49)
**Role names.** One piece of a kind: the kind (`coil`, `contact`, `pole`, `fuse`). Several: the kind and a number
from 1, `contact-1` … `contact-4`. Validator: no change (roles are already unique per part).
**New bundled templates** (`library/parts/generic/`, SF-08 rules, each with internal links and tag prefix):

| Id | Roles | Pins |
|---|---|---|
| `generic/relay-2co` | coil, contact-1, contact-2 | 85-86; 30-87a-87, 21-22-24 |
| `generic/relay-4co` | coil, contact-1 … contact-4 | 85-86; 30-87a-87, 21-22-24, 31-32-34, 41-42-44 |
| `generic/relay-2no` | coil, contact-1, contact-2 | 85-86; 30-87, 23-24 |
| `generic/switch-2pole` | pole-1, pole-2 | 11-12, 21-22 |

Pin ids: the coil and the first contact use DIN 72552 (85, 86, 30, 87, 87a), as automotive relays do; DIN 72552 has no
numbers for further contacts, so they use the IEC 61810 form (21-22-24, 31-32-34). The owner may change them at the
S2c gate-in; real parts keep their maker's numbers.

`generic/micro-relay-5pin` keeps `coil` and `contact` (one changeover). Assign part (SF-07) filters *Compatible*
with **at least as many pieces of each kind** as the device has placed (in addition to SF-07's pin rule), so a relay
with three contacts drawn is offered only parts with three or more contacts.
**Tests.** `LibraryTemplatesTests` rows; `ChangePartViewModelTests`: a device with 3 contacts placed hides the 2CO.

### MD-08 Places that list pieces
The Tool tab *Device* combo (SF-06), `PD`, the device tree (MD-02), *Join to device…* (MD-03) and *Quick insert*
(SR-INS-18, S7) all read MD-01, so they agree. `PD K1` with no role takes the first free piece; when nothing is free it
says `K1 is fully placed` / `K1 đã đặt hết` and takes the main piece (a deliberate repeat, DATA006 warns).

### MD-09 (withdrawn 2026-11-13)
*A generic device growing to a bigger template by itself* was proposed and dropped: it changes the part behind the
user's back, against part-driven drawing (ADR 0020). When a device has no free piece, `JOIN_NO_FREE` and `PD` say so
and offer *Assign part…* filtered to parts with enough pieces (MD-07).

### MD-10 Change part by function (amends SF-07, `ChangeDevicePart`)
**Today.** The dialog pre-fills the pin map by pin id, then by position; a placed role is kept only when the new part
has a role of **the same name**, else the symbol becomes the generated box (`ChangeDevicePart.FollowSymbol`).
**Role map.** Computed before the pin map, shown in the dialog above it:
```
Pieces          K1 now                      new part
coil            85-86       (1.2A)     →    coil         85-86
contact         30-87a-87   (3.4B)     →    contact-1    30-87a-87
—                                           contact-2    21-22-24        spare
```
- Placed roles first, in part order: each takes a free role of the new part of the **same kind** (MD-01 contact kind;
  a changeover can take NO or NC, the reverse is a warning ⚠ in the row), same symbol before a variant, by order.
- A role row is a combo: the user may pick another free role of the new part, or `(split to new device)` /
  `(tách sang thiết bị mới)`, or `(delete symbol)` / `(xoá ký hiệu)`. A placed role with no match defaults to
  **split**: a new device with the old part and the next free tag (`DeviceTagSuggester`, e.g. `K2`) takes the symbol
  and its wires, so nothing is lost.
**Pin map.** For each matched role, pins are paired **through the symbol pins** of the two maps (old `14` → symbol pin
`14` → new part pin of symbol pin `14`); pins not on any role are then paired by id, then left to the user. The rows
from roles are read-only in the pin table (change the role row instead). For pins on no role (ECUs, connectors), pairs
are made by I/O channel: same kind and same channel name; then the same pin; then the same pin id on another port; then
same kind in order; then the same pin name (as built 2026-11-14: an exact pin match beats "same kind in order", so a
like-for-like replacement keeps every wire where it was). Two roles of one function drawn by different symbols pair by
contact function (common / NO / NC), else by pin id, and only when nothing else is known by drawing order.
A split role whose pins are assigned in a harness, or whose bus member would end on two devices, refuses the change
(the same rule as a join): the user frees it first.
**What follows.** Symbols get the new role id; wires, pin notes, I/O assignments and cavity assignments follow the pin
map (existing `ChangeDevicePart` behaviour); split rows run `AddDevice` + `JoinSymbolToDevice` (CORE-F8) in the same
`Transaction`, one undo step "Change part of K1".
**Layer.** Core (`ChangeDevicePart` gains `RoleMap: ValueDictionary<string, string>`, CORE-F2 note; a role missing from the
map keeps today's rule), App/Schematic (`ChangePartViewModel`). **Tests (first).** `ChangeDevicePartTests`: micro relay
(`contact`) → relay-2co (`contact-1`): the contact symbol keeps its drawing, wire on 87 ends on new 87; a NC drawn
onto a part with only NO → warning row; 3 contacts onto a 2CO → third split to a new device with its wires; undo.

### MD-11 Default part of a symbol (ADR 0020 §3)
> **Withdrawn (ADR 0023 §3, P6 c4).** A symbol has no default part: drawn first, it makes a device with no part.
- Taking a symbol from the Symbols tab places its **default part**: the first part in catalog priority whose
  `defaultFor` names the symbol (bundled templates name theirs; a user or company library may name a real part).
- The Symbols tab row shows the default part on its second line: `Relay coil` / `micro-relay-5pin · Generic ◇`; the Tool
  tab *Part* combo (SF-07) starts on it, labelled by its description, not `(generic)`.
- A symbol with no default part keeps SF-03's plain part (`local/<ns>.<id>`), so a user symbol can still be drawn.
**Layer.** Core (`Part.DefaultFor`, `PartTemplates.DefaultFor` reads it), IO, Schematic module. **Tests.**
`PartTemplatesTests`: a user library part with `defaultFor: relay-coil` before the bundled template wins; a real part
default is not generic; `SymbolsTabTests`: the second line.

### MD-12 Optional symbol pins (D-56)
**Behaviour.** A library symbol pin may be `optional`. A part's map must name every pin that is not optional; an
optional pin it does not name is **not drawn**: no anchor, no stub, no pin text. A graphic primitive belongs to a pin
when it carries `pin` (its stub, a pin label); such a primitive is drawn only when that pin is. Pins never move when
others are hidden (D-57): pin positions are part of the drawing, and wires drawn to them must not shift when the part
changes.
**Symbol pin ids are functions**, DIN 72552 where it has a name (`B+`, `B-`, `D+`, `DF`, `W`, `30`, `31`, `50`, `45`),
else a short function name (`IG`, `S`, `LIN`); part pins keep the maker's names (`B`, `L`, `FR`), and the drawing shows
the part's pin names (as today).
**Validator.** `SYMBOL_ALL_PINS_OPTIONAL` (a symbol needs one pin that is not optional), `SYMBOL_PRIMITIVE_PIN_UNKNOWN`;
`PART_SYMBOL_PIN_MISSING` counts non-optional pins only.
**Tests.** see the work plan, slice c.

### MD-13 Pin layout of shared symbols, the alternator (D-58)
- A new symbol is made for a different **picture or pin layout**, never for a different pin count or pin names.
- Layout rule for bundled symbols (16-drawing-standard §1): supply on top, ground at the bottom, control and signal pins
  spread on both sides; an optional pin is never the only pin on a side.
- `dcad.iec/alternator` (redrawn): circle with `G` and `~`; `B+` top (required); `B-` bottom; `IG`, `S`, `LIN` left;
  `D+`, `W`, `DF` right (all optional). A Bosch-style part maps B+, D+, W; a Denso-style part maps `B`→B+, `IG`→IG,
  `L`→D+, `S`→S; a LIN part maps B+, LIN. When a layout still looks wrong, a second symbol with the **same pin ids**
  and another layout is added (e.g. `alternator-2pin`), so part changes still match through symbol pins.
- `dcad.iec/starter-motor`: `30`, `50`, `31` required, `45` optional.
- ECUs and connectors keep the generated box (no map) or a symbol of their own (`palette: false`), one per piece when
  the ECU is drawn in pieces.

### MD-14 I/O symbols bound to channels (ADR 0021)
**Kinds of piece.** A device is drawn in *function pieces* declared by its part (roles: relays, safety relays,
switches) or in *channel pieces* chosen by the drawer (pins: ECUs, controllers, connectors). A channel piece is a
**bound** instance (a library symbol with the instance's own pin map) or a **generated** box (`PinSubset`).

**Since CR-51** an I/O channel placed alone is drawn as a card (`ChannelBox.Card`), not by the symbols below; they stay for drawings that
use them and as what *Insert ▸ Symbol* lists.

**Bundled I/O symbols** (`library/symbols/dcad.iec/`, symbol category `io`, names en + vi, palette on):

| Id | Pins (`ioKind`; optional in *italics*) | Picture |
|---|---|---|
| `io-out-hs` | `Q` (highSideOut) | square 7.5 × 5 mm, `▷` and the channel text, pin on the right |
| `io-out-ls` | `Q` (lowSideOut) | same, `▷` with a ground tick |
| `io-out-pwm` | `Q` (pwmOut) | same, `⊓⊔` mark |
| `io-out-hb` | `Q` (halfBridgeOut) | same, `⇅` mark |
| `io-out-ao` | `Q` (analogOut) | same, `AO` text (CR-50) |
| `io-in-di` | `I` (digitalIn) | square, `◁`, pin on the left |
| `io-in-ai` | `I` (analogInVoltage) | square, `◁` and `∿` |
| `io-supply` | `V` (sensorSupply), *`G`* (sensorGround) | square, `+5V` text |
| `io-power` | `L+` (powerIn), *`M`* (groundIn) | square, pins top and bottom |
| `io-can` | `H` (can), `L` (can) | square, `CAN`, two pins on the right |
| `io-block-8-hs` | `L+` (powerIn), *`M`*, `Q0` (highSideOut), *`Q1`…`Q7`* | box 40 × 15 mm, outputs along the bottom, supply on top |
| `io-block-8-di` | `I0` (digitalIn), *`I1`…`I7`*, *`M`* | box, inputs along the top |
| `io-block-4-ai` | `I0` (analogInVoltage), *`I1`…`I3`*, *`V`* (sensorSupply), *`G`* | box, inputs along the top |

Each I/O symbol shows, inside, the device tag, the channel name of each bound pin (`IoChannel.ChannelName`, else the
part pin name) and, outside, the cross-reference to the device's main piece (MD-05). The text anchors are `label.tag`,
`label.channel.<symbolPin>` (new anchor names, SymbolAnchorNames).
**Templates for a provisional device** (`library/parts/generic/`, `defaultFor` the symbol): one per I/O symbol,
`io-point-<symbol without io->` (`io-point-out-hs`, `io-point-in-di`, `io-point-block-8-hs`, …): one pin per symbol pin
with the matching `IoChannel`, category `controller`, tag prefix `A`, so an I/O symbol placed with no device chosen is
a valid device at once (D-50). Symbol category `controller` (a bare `io` is not a valid category).

**Placing (Tool tab, SC-TOOL-04).** With an I/O symbol in hand:
- *Device*: `(new) A3` (the provisional template) and every device whose part has **free pins of the symbol's
  first required pin kind**, as `A1 · BCM · 12 HS free`; the last used is the default.
- *Channel* (`Kênh`): the free pins of that kind of the chosen device, as `X1:12  HS_03`, in part order; the default is
  the first free. For a block symbol, it is the *first* channel: the other kind-matching pins of the symbol take the
  next free pins of their kind in part order; pins with no free channel stay unbound (optional) or block the click
  with `A1 has no free highSideOut for Q0` / `A1 không còn kênh highSideOut trống cho Q0` (required).
- A click with an existing device places a **bound** instance (`PlaceSymbol` with `Symbol` + `PinMap`, one step
  `Place A1 · HS_03`); the channel moves to the next free one, so clicking down a page draws HS_03, HS_04, …
- With `(new)`, a click places the provisional device's role instance; joining it later (below) binds it.

**Defining later (Properties ▸ Symbol section).** For a bound instance, or any instance of a provisional I/O
device: *Device* (combo of devices with free pins of the kind, plus the current one) and one *Channel* row per symbol
pin (combo: the device's pins of a supporting kind, free first, used ones marked `• 3.2B`; `(none)` for optional pins).
A change runs `BindSymbolPins` (ADR 0021 §7): one undo step, wire ends move by symbol pin; choosing another device is a
join and follows MD-03 (the provisional device goes when empty). The context menu entry *Join to device…* (MD-03)
offers, for an I/O symbol, devices with free pins of its kind, and binds to the first free channel.

**Joining when the target has no role for the symbol.** MD-03's matching is extended: if the target has no free role
for the symbol but has free pins of the symbol's pin kinds, the instance becomes **bound** to those pins (first free in
part order) instead of `JOIN_NO_FREE`.

**Device tree (MD-02).** A device with channel pieces lists free pins grouped by I/O kind:
`A1 ▸ HS outputs: 12 free · DI inputs: 8 free · CAN: 1 free`; Enter on a group takes in hand the first bundled I/O
symbol (category `io`, one required pin of that kind, by name) bound to its first free pin; on a single free pin, the
same for that pin.

**DRC.** ELEC006 (warning) *I/O symbol on a channel of another kind*: `A1 · X1:20 is digitalIn, drawn by io-out-hs
(3.2B)` / `A1 · X1:20 là digitalIn, được vẽ bằng io-out-hs (3.2B)`; a pin with no `IoChannel` and a symbol pin with no
`ioKind` are never reported. DATA006 counts bound pins (MD-06).

**Strings.** `ToolOptionChannel` "Channel" / "Kênh"; `ToolOptionFreeChannels` "{0} · {1} {2} free" / "{0} · {1}: còn
{2} {3}"; `PropertiesChannel` "Channel {0}" / "Kênh {0}"; `ChannelNone` "(none)" / "(không)"; `ChannelUsedAt` "• {0}";
`NoFreeChannel` (above); `DesignFreeChannels` "{0}: {1} free" / "{0}: còn {1}"; I/O kind names per `IoKind` (en, vi).
**Tests.** see the work plan, slice k.

### MD-15 Safety relay and other function-piece devices
No special object: a safety relay is a part with roles (ADR 0020). Bundled example template
`generic/safety-relay-2ch` (category `relay` - a bare `safetyRelay` is not a valid category name, a plugin would use
`namespace/name`; tag prefix `K`; `defaultFor` safety-supply and safety-input):

| Role | Symbol | Pins | Internal link |
|---|---|---|---|
| `supply` | `dcad.iec/safety-supply` (new: box with `A1`, `A2`) | A1, A2 | `coil` (so the contact image appears, MD-04) |
| `input-1` | `dcad.iec/safety-input` (new: box with two pins) | S11, S12 | other |
| `input-2` | `dcad.iec/safety-input` | S21, S22 | other |
| `reset` | `dcad.iec/safety-input` | S33, S34 | other |
| `safe-1` | `dcad.iec/contact-no` | 13, 14 | contactNO |
| `safe-2` | `dcad.iec/contact-no` | 23, 24 | contactNO |
| `aux` | `dcad.iec/contact-nc` | 41, 42 | contactNC |

The contact image under `supply` lists 13-14, 23-24, 41-42 with their locations or `—`. The same pattern serves
contactors, motor protection switches and multi-pole switches; adding one is a library file, not code.

---

## C. Slices (PLAN S2c)

The build order, file by file, is [s2c-work-plan.md](../../s2c-work-plan.md): **a** one symbol path · **b** default part
of a symbol · **c** optional pins (MD-12, MD-13) · **d** MD-01, MD-06 · **e** MD-07 · **f** MD-10 · **g** MD-04, MD-05 ·
**h** MD-02 · **i** MD-03 · **j** MD-14, MD-15 (ADR 0021) · **k** MD-08, MD-11, acceptance.

## D. Acceptance (S2c)

**Owner's gate 2026-11-14: every row passed ✅** (acceptance.md section S). The items MD-01…MD-15 are Done and frozen.

| Given | When | Then |
|---|---|---|
| page 1, a `generic/relay-4co` coil K1 placed | open the Design tab | K1 shows `4 free`; contacts listed with pins and `— free` |
| the tree | Enter on `contact-1 — free`, click on page 3 | contact-1 is on page 3; the tree and the contact image under K1 show its zone; contact-1 shows the coil's location |
| K1 with contacts 1, 2 placed | look under the coil | four lines: two locations, two `—`, contact glyphs |
| page 5 | take *NO contact* from the Symbols tab, click, wire both pins, type `K1` as its tag, J | the contact is K1's next free matching contact, wires end on K1's pins, the temporary device is gone; one undo restores it |
| contact-1 of K1 placed | `PD K1 contact-1`, click on page 6 | DRC DATA006 warns `K1 · contact-1 is drawn twice` with both locations |
| K1 | rename to K2 | every piece on every page shows K2; wires unchanged |
| K1 with 3 contacts placed | *Assign part…* | `generic/relay-2co` is not offered under *Compatible only* |
| K1 = micro relay, coil and contact placed, wire 1009 on 87 | *Assign part…* → `generic/relay-2co` | role rows `coil → coil`, `contact → contact-1`, `contact-2 spare`; OK: the contact keeps its drawing, 1009 still on 87, the contact image shows `—` for contact-2 |
| K1 with 3 contacts, *Compatible only* off | choose `generic/relay-2co` | the third contact row says *split*; OK: a new device (next free K tag) holds it with its wires; one undo restores K1 |
| a user library part names `relay-coil` in `defaultFor` | take *Relay coil* from the Symbols tab | the row and the Tool tab show that part; the click places it |
| parts mapping B+/D+/W, B/IG/L/S and B+/LIN to `dcad.iec/alternator` | place one of each | three alternators, the same circle, B+ on top in all three, only their mapped pins drawn, pin names as the maker's |
| alternator G1 (B+/D+/W), wire on D+ | *Assign part…* → the Denso-style part | wire ends on `L`; W had no wire and goes; one undo |
| `generic/bcm-48` A1 | draw X1:1–3 on page 1 and X2:1–2 on page 4 | the tree shows `43 pins free`; each frame shows the other's location; DATA006 when X1:1 is drawn again |
| A1 = bcm-48 with wires on LS1 and AI1 | *Assign part…* → a 50-pin ECU with channels LS1 and AI1 on other pins | the pin rows pair by channel; wires end on the new pins |
| A1 = bcm-48 | take *Digital output (low-side)* (`io-out-ls`), Device `A1`, click three times on page 6 | three bound symbols LS1, LS2, LS3 in one column of clicks; the tree shows the low-side outputs free count down by 3 |
| one of them, wired to a lamp | Properties ▸ Channel = `X2:5 LS5` | the symbol shows LS5; the wire ends on X2:5; one undo |
| page 7 | take *Input block 8*, Device `A1`, First channel `X1:3 IGN`, click | one block with I0…I7 bound to the next eight free digital inputs; unbound optional pins not drawn |
| page 8 | take *Digital output (high-side)* with Device `(new) A3`, click, wire it, then Properties ▸ Device = `A1` | the symbol is bound to A1's first free high-side channel, its wire moved there, A3 is gone |
| an `io-out-hs` bound to a digital input (via the channel combo) | Run DRC | ELEC006 warning with the location |
| `generic/safety-relay-2ch` K5 | place supply on page 1, safe-1 on page 3 | the contact image under the supply lists 13-14 → 3.x, 23-24 —, 41-42 — |
| UI language vi | the steps above | tree, questions, DRC text in Vietnamese |
