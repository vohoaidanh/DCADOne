> **Spec area of [docs/ui](../../README.md)** · Workspace: Schematic · Plan step: **S2c** ([PLAN.md](../../PLAN.md)) · Item status is tracked in [PLAN.md](../../PLAN.md) · Decisions: [CR-09](../../decisions.md#4-change-requests), D-49…D-52

# 21 — Devices drawn in pieces: functions, the device tree, joining a symbol, the contact image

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
   stays (its other symbols keep it).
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
| `generic/relay-2co` | coil, contact-1, contact-2 | A1-A2; 11-12-14, 21-22-24 |
| `generic/relay-4co` | coil, contact-1 … contact-4 | A1-A2; 11-12-14 … 41-42-44 |
| `generic/relay-2no` | coil, contact-1, contact-2 | A1-A2; 13-14, 23-24 |
| `generic/switch-2pole` | pole-1, pole-2 | 11-12, 21-22 |

`generic/micro-relay-5pin` keeps `coil` and `contact` (one changeover). Assign part (SF-07) filters *Compatible*
with **at least as many pieces of each kind** as the device has placed (in addition to SF-07's pin rule), so a relay
with three contacts drawn is offered only parts with three or more contacts.
**Tests.** `LibraryTemplatesTests` rows; `ChangePartViewModelTests`: a device with 3 contacts placed hides the 2CO.

### MD-08 Places that list pieces
The Tool tab *Device* combo (SF-06), `PD`, the device tree (MD-02), *Join to device…* (MD-03) and *Quick insert*
(SR-INS-18, S7) all read MD-01, so they agree. `PD K1` with no role takes the first free piece; when nothing is free it
says `K1 is fully placed` / `K1 đã đặt hết` and takes the main piece (a deliberate repeat, DATA006 warns).

---

## C. Slices (PLAN S2c)

**a** MD-01, MD-06 (Engine + DRC, test-first) · **b** MD-07 role names and bundled templates, the Assign-part filter ·
**c** MD-04, MD-05 contact image v2 · **d** MD-02 device tree · **e** CORE-F8 `JoinSymbolToDevice` and MD-03 entries ·
**f** MD-08 consistency, `PD` messages, acceptance run.

## D. Acceptance (S2c)

| Given | When | Then |
|---|---|---|
| page 1, a `generic/relay-4co` coil K1 placed | open the Design tab | K1 shows `4 free`; contacts listed with pins and `— free` |
| the tree | Enter on `contact-1 — free`, click on page 3 | contact-1 is on page 3; the tree and the contact image under K1 show its zone; contact-1 shows the coil's location |
| K1 with contacts 1, 2 placed | look under the coil | four lines: two locations, two `—`, contact glyphs |
| page 5 | take *NO contact* from the Symbols tab, click, wire both pins, type `K1` as its tag, J | the contact is K1's next free matching contact, wires end on K1's pins, the temporary device is gone; one undo restores it |
| contact-1 of K1 placed | `PD K1 contact-1`, click on page 6 | DRC DATA006 warns `K1 · contact-1 is drawn twice` with both locations |
| K1 | rename to K2 | every piece on every page shows K2; wires unchanged |
| K1 with 3 contacts placed | *Assign part…* | `generic/relay-2co` is not offered under *Compatible only* |
| UI language vi | the steps above | tree, questions, DRC text in Vietnamese |
