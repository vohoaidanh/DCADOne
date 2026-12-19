# Symbol groups and the symbol set (CR-40, approved 2026-12-18)

How symbols are gathered in the Insert dialog and the Library, who may change that, and which symbols the bundled library
lacks. The dialog is [DL-09](dialogs.md#dl-09-symbol-selection-dialog-cr-10-step-s3-e2) (CR-39); the model is
[ADR 0023](../../../adr/0023-functions-parts-and-devices-the-eplan-way.md).

## 1. Three questions, three places

| Question | Answered by | Who changes it |
|---|---|---|
| What is it electrically (points, links, I/O kind)? | function type | dcad, or a library that adds a type |
| Where does a user look for it? | **symbol group** (this page) | dcad; each library on top |
| What is bought (blade / maxi fuse, coolant / oil sensor, 24 V, SIL 2)? | part, product group, values | P11, the company |

A symbol group is for finding only. It never decides a tag prefix, a DRC rule, pins or compatibility.

**Rule for a new symbol:** only when the drawing or the points differ. Another maker, rating or place of use is a part.

## 2. Data

`symbol-groups.json` at the root of any library - the bundled one, a company's, a user's own. Same name and same format in
each; there is no "system" or "company" kind of file.

```json
{
  "formatVersion": 1,
  "groups": [
    { "id": "dcad/io", "names": { "en": "Controller I/O", "vi": "I/O bộ điều khiển" }, "order": 60 },
    { "id": "dcad/io-in", "parent": "dcad/io", "names": { "en": "Inputs", "vi": "Ngõ vào" }, "order": 10 }
  ],
  "functions": { "dcad/fuse": "acme/power-box" },
  "symbols": { "dcad.iec/hall-sensor": "acme/speed" },
  "hidden": [ "dcad.iec/ground-earth" ]
}
```

- A group's `id` is a **stable key, not a path**; its place is `parent` (`"/"` = top level). Renaming or moving a group
  changes no other line. (Product groups keep their path ids: parts store them and they inherit by path, ADR 0023.)
- `functions` and `symbols` place a whole type or one symbol - dcad's own arrangement is the bundled library's file. Neither a
  symbol nor a function type says its group: a project embeds its types, so a group there would be in the project too (`FunctionDefinition.Group`
  was removed in slice a; an old file's `group` is read and dropped).
- That a block supplies current (a battery, an alternator) was read from its group by ELEC005; it is now said by the type itself (`source`).
- `hidden` takes symbols out of the Insert dialog, never out of the Library page or a drawing.

### Merge (Core `SymbolGroups`, the one place that decides)

1. Groups: from the bundled library up, by id and **field by field** - a company that gives only `names.vi` keeps dcad's
   parent and order.
2. Place of a symbol: from the **highest** library down, the first library with an entry wins; inside one library `symbols`
   goes before `functions`. So a company's rule for a type also wins over dcad's rule for one symbol.
3. No entry: *Other*. An entry that names an unknown group is passed over - the symbol stays where the library below puts it.
4. Bad data (unknown parent, a cycle, a place in an unknown group) is a library problem, shown in Settings ▸ Libraries; a
   group with an unknown parent or in a cycle stands at the top level. An entry for a symbol nobody has is **kept** and not a
   problem: its library may be missing now.

A new symbol dcad adds later lands by its type, so it follows a company's `functions` move with no edit.

**Not in the project.** A project stores neither groups nor places: two people opening it would otherwise fight over a view,
and the organisation would differ from job to job. A personal arrangement is an entry in the user's own library.

## 3. Screens

- **Insert ▸ Symbol:** the tree is groups only, as deep as the data says. The function-type level of CR-39 goes: today most
  of its entries hold one symbol and repeat the table row. The list still stands in type order.
- Every symbol has **one** place. Other ways to look are filters, not more branches; a count is the number of distinct
  symbols below a node.
- **Above the tree:** *Recent*, *Favourites*, *In this project* (both tabs). One list with the Library page for the first two.
- **Filter** adds *Standard*. Function, I/O kind and keywords are found by the search.
- **Library page ▸ Symbols ▸ *Arrange groups*** edits the groups in the tree itself (§3a; there is no table page). The
  Function types page has no group column; a type is placed with *Move to group…*.
- **Library page, right-click on a symbol:** *Move to group…* (this symbol / every symbol of this type), written to the
  library the user chooses; *Hide in Insert*; *Reset to default*. A symbol moved or hidden this way shows *Custom place*
  with the library that says so.
- Removing a group of one's own asks first, naming how many places return to default.

### 3a. The Library page (CR-41)

The page was drawn again after the owner's picture in CR-42 (layout: [library.md LB-04](library.md)); the rules below hold.

Approved and built 2026-12-18. Mockup: [library-manager-v3.html](../library-manager-v3.html) (`#arrange`, `#move`,
`#blocked`, `#group`).

- **Left pane:** *Libraries* (All, This project, each library with a lock when read-only) and below it one *Groups* tree for the
  chosen library. Parts use the same pane with the product groups.
- **List** (Symbols): library.md LB-05. A symbol placed by a library of the user's says *Custom* and names that library.
- **Filters**, behind the funnel of the search box: *All*, *Custom place n*, *Hidden in Insert n*.
- **Inspector ▸ Where it is listed:** the group's path, which library decides it and whether for the symbol or its type, dcad's
  own place when it differs, and whether Insert offers it; *Move to group…*, *Reset to default*.
- **Arrange groups** is a state of the page, the tab *Groups* of the left pane (CR-43). The bottom bar names the library written to (writable ones only), the last change, *Undo*,
  *Discard* and *Save n changes*; Ctrl+Z, Ctrl+Y and Ctrl+S are the page's meanwhile. A symbol is dragged onto a group; a group
  picked in the tree is shown in the inspector with its names (en, vi), its parent and *Remove group…* (*Reset to default* for a
  group another library made). Empty groups show here only, but a group dcad does not have shows always (CR-44). Nothing is written before *Save*,
  which is one write and one reload. Leaving with changes asks.
- **Right click on a group (CR-44)**, on both tabs: *New group inside*, *Rename* (F2, typed in the tree), *Move group into ▸*,
  *Move symbol "…" here*, *Remove group…* / *Reset to default*.
- **Outside Arrange**, the group menu, *Move to group…* and *Hide in Insert* write at once, one entry each. Nothing can be dragged.
- **Overruled:** when a library above the one written to already decides the same thing (the symbol's place, its type's place, a
  group's name or parent), the change is refused and the page says which library decides and what to do. The entry would
  be written and change nothing.
- **Reset** takes away the entry of the library written to; the symbol goes where the libraries below put it, which is
  dcad's place only when none of them has an entry.
- **Save and others:** Save reads the file again and applies the user's changes entry by entry, so a colleague's change to another
  entry of a shared library stays.

### Left out, and why

| Idea | Reason |
|---|---|
| Tags `domain: lv/hv`, `safety: pl/sil` on symbols | a fuse is drawn the same at 24 V and 800 V; voltage, PL and SIL belong to the part or the device. Filter them in the Part tab. |
| Tags `bus`, `role` on symbols | already said by the function type and its I/O kind; a second copy could disagree |
| `move_map` in the project | see §2 |
| View profiles | later, if Recent / Favourites / filters prove too little. A profile would be a saved filter, so nothing here blocks it. Hydraulics is another domain (ADR 0014). |
| One symbol in several branches | the second place hides which one to maintain; search and filters answer it |
| Suggesting a symbol from a chosen part | exists: a part's functions name their symbols; a symbol placed first gets its part by *Assign part* |

## 4. The tree and the symbol set

Bold = first wave. A new drawing with other points or links also brings a function type.

| Group (id) | Below it | In the library | To draw | Later |
|---|---|---|---|---|
| Supply & ground (`supply`) | Sources · Grounds | battery, battery-multicell, alternator, ground-chassis, ground-earth, ground-signal | **dc-dc**, dc-dc-isolated | supply rail KL.30 / 15 / 31 (§5) |
| Protection (`protection`) | - | fuse, fusible-link, circuit-breaker | **tvs**, tvs-bidirectional, ptc-resettable, varistor | pyro fuse |
| Relays & contactors (`relays`) | Coils · Contacts | relay-coil, contact-no, contact-nc, contact-changeover | **coil-diode**, **coil-resistor**, **contact-power-no**, coil-latching, contact-no-on-delay, contact-no-off-delay, flasher | - |
| Switches & controls (`switches`) | Operated by hand · Operated by the process | push-button, switch-toggle, switch-rotary, switch-ignition | **push-button-nc**, **switch-changeover**, **battery-disconnect**, **limit-switch-no**, **limit-switch-nc**, **pressure-switch**, push-button-latching, temperature-switch, level-switch, reed-switch, joystick | - |
| Safety (`safety`) | - | emergency-stop, safety-input, safety-supply | emergency-stop-2ch, interlock-2ch | HVIL |
| Controller I/O (`io`) | Inputs · Outputs · Supply & reference · Networks · Blocks | io-in-ai, io-in-di, io-out-ao, io-out-hb, io-out-hs, io-out-ls, io-out-pwm, io-power, io-supply, io-can, io-block-4-ai, io-block-8-di, io-block-8-hs | the eight types that have no symbol: **io-ai-c**, **io-ai-r**, **io-fi**, **io-ground**, **io-sensor-gnd**, **io-lin**, io-canfd, io-eth; io-out-bridge | - |
| Networks (`network`) | - | can-node, termination-resistor | **diagnostic-9pin** (J1939-13), **diagnostic-16pin** (OBD), lin-node, rs485-node, ethernet-node | - |
| Sensors (`sensors`) | - | sensor-2wire, sensor-3wire, sensor-pressure, sensor-temperature, hall-sensor | **shunt**, **sensor-position**, **sensor-level**, sensor-inductive, sensor-current, encoder | insulation monitor |
| Loads & indicators (`loads`) | Lamps · Motors · Valves & heaters · Sound & gauges | lamp, lamp-dual, led, motor, starter-motor, solenoid, heater, horn, speaker | **motor-2speed**, **motor-bldc**, **valve-proportional**, buzzer, gauge, injector, clutch-magnetic | three-phase motor |
| Discrete components (`discrete`) | Passive · Semiconductors | resistor, capacitor, potentiometer, diode, diode-zener, mosfet-n, mosfet-p, transistor-npn, transistor-pnp | **capacitor-polarized**, **inductor**, diode-schottky, choke-common-mode, optocoupler | - |
| Connection points (`connection`) | - | terminal, connector-pin, connector-socket | - | - |

60 in the library + 58 to draw = 118. First wave: 27. Seven of the 60 are not offered in the Insert dialog (`palette: false`:
the three grounds, terminal, connector-pin, connector-socket, can-node), because a command places them; they keep their group for
the Library page, and a group with nothing to offer is not shown in Insert.

Not symbols: off-page links, splices and labels are commands; twisted pairs and shields belong to the wire or cable; HV zones
and dashed groups are page shapes; legends are tables. Pre-charge, main + / main − and an H-bridge of parts are circuits: a
macro (EPLAN's word), which needs a CR of its own.

## 5. Open, not decided here

- **Supply rail symbol** (KL.30 …): EPLAN draws a *potential* - a name carried by the net. dcad has a signal name on a wire
  (CR-32) but no potential. One symbol with a name, not one symbol per rail; needs its own CR.
- **High voltage:** with the `high-voltage` product group ADR 0023 §2 foresees.

## 6. Slices

| Slice | Content | Done when |
|---|---|---|
| a | Core `SymbolGroups` (merge, place, validation, test-first), IO file, bundled `symbol-groups.json`, the names leave `CategoryNames.resx`, every reader through it | rules §2 tested; architecture test: the layers are read in one place. **Built 2026-12-18** |
| b | Insert tree from groups, Library page filter by group, *Standard* filter | screenshots, counts test. **Built 2026-12-18** |
| c | *Arrange groups* on the Library page (CR-41), *Move to group…*, hide, reset, *Custom place* | a company library rearranged without touching dcad's files. **Built 2026-12-18** |
| d | *Recent*, *Favourites*, *In this project* in Insert | shared with the Library page. **Built 2026-12-18**: nodes above the tree on both tabs (and in the part dialogs); a star on each row (Ctrl+D); `RecentlyUsed` and `Favourites` in `Dcad.Sdk.Library`; the page records what is taken in hand, wherever it came from |
| e | first-wave symbols, function types, en / vi names and keywords; "(ADR 0021 …)" leaves the old descriptions | drawn to docs/16; owner looks at a sheet of all of them. **Built 2026-12-18** (notes below), waits for the owner's look |
| f | the other symbols | same |

**Slice e as built.** 27 symbols, 16 new function types (the six I/O symbols draw types that were there; a coil with a diode or a
resistor and a proportional valve are variants of the coil and the solenoid, the position and level sensors of the 3- and 2-wire
sensors). Ids differ from the table where a variant must sort after the symbol its type is drawn by first: `relay-coil-diode`,
`relay-coil-resistor`; the I/O inputs follow their neighbours: `io-in-ai-c`, `io-in-ai-r`, `io-in-fi`. Found while building: the tag
letter came from a table in code, so the `tagPrefix` of a library's product groups had no effect (a resistor was `A1`, now `R1`); and
a type no product group starts with (an NC contact) had no group at all - it names it itself now (`startsIn`, docs/05 §7).
The sheet: `Export_SymbolSheet_To_Png` (`DCAD_SYMBOLS` chooses the symbols).

P11 (parts) can start after e's first wave. a…d change no drawing.

### Tests that must exist

1. Renaming, moving, hiding or regrouping leaves every project file byte for byte the same, with the same nets and cross-references.
2. *All* equals the number of distinct symbols shown, at any depth, with any arrangement.
3. A newer bundled library under a company's file: the company's names and moves stay, new symbols appear by their type.
4. Removing a library's `symbol-groups.json` gives exactly the arrangement below it; unknown group, unknown parent, cycle: no symbol lost.
5. Group ids are stable: renaming changes only that group's lines in the file; written files are canonical.
