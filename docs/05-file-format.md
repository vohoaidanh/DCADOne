# 05 — Project File Format v1

License of this specification: CC-BY 4.0. See ADR 0004.
Implemented in `Dcad.IO.Project` (M2). JSON Schemas: [`schemas/v1`](../schemas/v1). Reference project:
[`samples/headlamp.dcad`](../samples/headlamp.dcad).

## 1. Layout

A project is a **folder** with the extension `.dcad`:

```
MyBus.dcad/
├─ project.json            # meta, settings, locations, colors, sheet templates, options, configurations, revisions
├─ devices.json            # all devices (sorted by tag, then id)
├─ wires.json              # all wires (sorted by number, then id)
├─ cables.json             # multi-core cables (sorted by tag, then id)
├─ networks.json           # CAN/LIN/Ethernet networks (sorted by name, then id)
├─ ext/<plugin-id>/        # plugin-owned collections (ADR 0013), preserved even if plugin is missing
├─ sheets/
│  └─ <sheet-id>.json      # one file per sheet, named by stable id (number/title inside)
├─ harnesses/
│  └─ <harness-id>.json    # harness + its own topology, named by stable id
├─ parts/                  # custom parts + embedded copies of used library parts (ADR 0012)
│  └─ <mfr-slug>/<mpn-slug>.json
├─ symbols/                # embedded copies of the library symbols those parts use (ADR 0018)
│  └─ <namespace>/<id>.json
├─ .gitignore              # generated once if missing; never overwritten
├─ .autosave/              # autosave snapshots (ignored by git)
├─ .backup/<id>/           # previous saved versions, newest K kept (ignored by git)
└─ .saving                 # exists only while a save replaces files (ignored by git)
```

Files are named by **stable ids**, not by tags/titles, so renaming a sheet or harness never
renames files (clean git history). `project.json` is required; the other top-level files may be
missing (= empty). Files dcad does not own (a `README.md`, notes in a sub folder, non-JSON files
under `ext/`) are never modified or deleted; the loader reports them as ignored.

Part file names: `<mfr-slug>/<mpn-slug>` are the two halves of the part id. A half that Windows
cannot store (`nul`, `com1.x`, a leading or trailing dot) is wrapped in `~` (`~nul~`); part ids never
contain `~`, so the mapping stays one-to-one. The file name is not authoritative: the `id` inside is.

Plugin files: `ext/<plugin-id>/<name>.json` (sub folders allowed), lower case `[a-z0-9._-]`,
portable names only; each holds any JSON value.

Why a folder: smaller diffs and fewer merge conflicts. A zipped single-file variant (`.dcadz`)
may be added later for e-mailing.

Symbol file names work the same way: `<namespace>/<id>` are the two halves of the symbol reference (`dcad.iec/relay-coil`).

## 2. Serialization rules (deterministic)

- UTF-8, no BOM, LF line endings, 2-space indent, one trailing newline.
- Property names `camelCase`; enums as `camelCase` strings (`contactNO`, `highSideOut`).
- Collections sorted by a stable key (stated per file) so re-saving an unchanged project yields
  byte-identical files. Lists whose order means something keep it (pins of a port, members of a
  network, revisions).
- Numbers: invariant culture, shortest round-trip form; every non-integer number dcad writes is
  rounded to 4 decimals (1e-4 mm). NaN and infinities are refused. Plugin data is not rounded.
- Instants: ISO 8601 in UTC with `Z` (`2026-10-18T00:00:00Z`); any ISO 8601 offset is read.
- Colors: `#RRGGBB` (upper-case hex). Rotation: degrees counter-clockwise (`90`, `180`, `270`).
- **Values equal to the model default are omitted** (empty strings and lists, `false`, default enum
  values, default numbers such as `bitrateKbps: 500`). Defaults are therefore part of the format:
  changing one requires a new `formatVersion` and a migration.
- Every dcad file starts with `"formatVersion": 1`. Plugin files under `ext/` have no format version
  of their own.
- Entities may contain `"ext": { "<pluginId>.<type>": <any JSON> }` (each value should carry its own
  `schemaVersion`). Entities with `ext`: device, harness connector, wire, cable, network, sheet,
  symbol, harness, topology node, segment, part. Unknown `ext` keys and `ext/` files are kept and
  re-written deterministically (never dropped).
- Polymorphic values carry `"kind"` (wire graphic anchors: `pin`, `offSheet`; primitives: `line`,
  `polyline`, `arc`, `circle`, `rect`, `text`). The reader accepts `kind` in any position.

## 3. Reading (untrusted input)

The reader is strict and reports the file, the JSON path and the line of the first problem:
syntax errors, comments, trailing commas, duplicate properties, unknown properties, missing
required properties, `null` where a value is required, wrong types, unknown enum values, invalid
ids, duplicate ids (in a file or across `sheets/`, `harnesses/`, `parts/` files), files over 64 MiB.
Links (symlinks/junctions) inside the project folder are refused.

Model invariants (`DocumentValidator`) are **not** load errors: the project opens and the
violations are listed as issues, so the user can repair it with normal commands.

## 4. Examples (from `samples/headlamp.dcad`)

`project.json` (start; nested objects shortened)
```json
{
  "formatVersion": 1,
  "meta": {
    "name": "Headlamp circuit (sample)",
    "description": "Low beam with relay, switch on the dash and an inline connector.",
    "author": "dcad contributors",
    "createdAt": "2026-10-18T00:00:00Z"
  },
  "locations": [
    { "code": "battery_box", "name": "Battery box", "harness": "0192f7c4-0006-7000-8000-000000000001" }
  ]
}
```
`settings` is omitted when all settings have their defaults. So is each value inside it. CR-24: `wireSizeDisplay` (`Mm2`,
`Awg`) says how wire sizes read (stored in mm² always); `units` maps a quantity id to the unit its values are shown in
(`{ "power": "kW", "temperature": "°F" }`), one of `Dcad.Core.Library.DisplayUnits.Choices`; values stay stored in base units. (Category default symbols
were removed by ADR 0020; a file with `defaultSymbols` no longer reads.)

`devices.json`
```json
{
  "formatVersion": 1,
  "devices": [
    {
      "id": "0192f7c4-0001-7000-8000-000000000006",
      "tag": "E1",
      "part": "generic/lamp-h7-12v-55w",
      "description": "Headlamp left",
      "location": "front_L",
      "harnessConnectors": [
        {
          "port": "X1",
          "tag": "E1.X1",
          "housing": "generic/housing-2way-f",
          "harness": "0192f7c4-0006-7000-8000-000000000001",
          "node": "0192f7c4-0008-7000-8000-000000000004"
        }
      ]
    }
  ]
}
```
A harness connector is identified by its device and `port`; `cavities` map a pin to a cavity,
terminal and seal.
A device's `functions` (ADR 0023 §3) are its pieces: `id`, `type` (a function block), `points` (block point to the
device's `port` / `pin`), `partFunction` (the main part's function it is; absent with no part) and the optional
`values` (the block's fields, base-unit numbers), `signal`, `load` (the id of the device it drives) and `notes`. A
device with no `parts` has exactly the pins its functions' points name; a pin belongs to one function, and a fixed
block's points are all there but its optional ones (`DEVICE_FUNCTION_PIN_SHARED`, `DEVICE_FUNCTION_POINTS`). With a
part, a function has its template's points and its type or one of the template's `alternatives`.
Splices, ground points and inline connectors are devices with no `parts` (ADR 0023 §3, P6 c2): a splice or a ground
point has one function per place it is drawn (type `dcad/splice` / `dcad/ground-point`, points `"1"`…`"n"` on pins `P.k`
numbered across the device), and every function of such a device is one node; an inline connector has one function per
mated cavity (type `dcad/inline-connector`, point `1` on `M.n`, point `2` on `F.n`). A temporary device is a device with
no part and one `dcad/black-box` function `box`. A device with no part gets one harness connector per port of its
functions. There is no `dynamicPins` field, no part port `dynamic`, no part `dynamicLinks` and no symbol `pins` (a
placed symbol draws a function: `function`, or the device's generated box without it).

`wires.json`
```json
{
  "formatVersion": 1,
  "wires": [
    {
      "id": "0192f7c4-0002-7000-8000-000000000009",
      "number": "1009",
      "a": { "device": "0192f7c4-0001-7000-8000-000000000004", "port": "P", "pin": "87" },
      "b": { "device": "0192f7c4-0001-7000-8000-000000000008", "port": "P", "pin": "1" },
      "csaMm2": 1.5,
      "color": "YE",
      "wireType": "generic/flry-b-1.5",
      "signal": "HEADLAMP"
    }
  ]
}
```

Sheet files contain symbol instances, wire graphics (vertices only; endpoints come from anchors),
labels and texts, each sorted by id. A symbol instance draws one function of its device (`function`, ADR 0023; `symbol` when
another library symbol of the block was chosen), several in one box (`box`, CR-50: `[{ "function": "in0100" },
{ "function": "can0", "side": "right" }]`, in drawing order; `side` only when it is not where the kind of the function belongs; a box of one function is the card of a channel, CR-51, its pin down
without a `side`), or
with neither the generated box of every pin. A function is drawn once, alone or in one box. A wire graphic with `vertices` keeps that manual path; one without them is routed
automatically when it is drawn (WR-03), so a path that can be computed is never stored. `routing` is written only for
the one case vertices cannot say: `"manual"` with no vertices, a straight wire the user reshaped.
```json
{
  "id": "0192f7c4-0004-7000-8000-000000000004",
  "wire": "0192f7c4-0002-7000-8000-000000000009",
  "start": { "kind": "offSheet", "position": { "x": 20, "y": 150 }, "direction": "left" },
  "end": { "kind": "pin", "symbol": "0192f7c4-0005-7000-8000-000000000007", "port": "P", "pin": "1" }
}
```

Harness files contain the harness and its topology (`nodes`, `segments` with `lengthMm` and
`protections`). In v1 every harness owns exactly one topology.

## 5. Saving

1. Serialize the whole document; compare with the files on disk. Nothing changed → nothing is written.
2. Write every changed file as `<name>.tmp` and flush it to disk. A failure here leaves the
   project untouched (temporary files are removed or ignored).
3. Copy the files being replaced to `.backup/<UTC timestamp>/` (written as `.partial`, then renamed,
   so a backup is either complete or ignored). Keep the newest K (default 5).
4. Create `.saving` (content: the backup id), replace the files, delete files of removed entities
   (only files dcad owns), then delete `.saving`.

On load, an existing `.saving` means a save was interrupted while replacing files: the project
may mix two versions. The loader reports it (`SAVE_INTERRUPTED`) with the backup id;
**Restore backup** makes the files equal to that backup (backing up the current state first).
Saving into a folder that is neither empty nor a dcad project is refused.

## 6. Versioning and migration

**Until the first public release** this format is not frozen (CR-04): it changes in place at version 1, with no
migration, and files saved by a development build may stop opening. The rules below apply from that release on.

- `formatVersion` is an integer, incremented on any breaking change (including a changed default).
- All dcad files of a project must have the same `formatVersion`.
- `Dcad.IO.Project.Migrations` contains `IMigration { int FromVersion; int ToVersion;
  void Apply(IDictionary<string, JsonNode> files) }` steps that edit the parsed files (keyed by
  relative path); the runner then stamps the new version on every file. Opening an older project
  runs migrations in memory; saving writes the current version. Opening a newer version than
  supported → refused with a clear message (no partial read).
- JSON Schemas live in `schemas/v1/*.schema.json` (draft-07; `common.schema.json` holds shared
  definitions). They describe every valid file, not only the canonical form, and are validated in
  tests against the writer output, the sample project and the bundled library. dcad itself does not
  use them at runtime (open-questions D2).

## 7. Library files

A library is a folder with a manifest and parts ([14-library-sharing.md](14-library-sharing.md)):

```
my-library/
├─ library.json              # formatVersion, id, name, version, author, license
├─ parts/<mfr-slug>/<mpn-slug>.json
├─ symbols/<namespace>/<id>.json
├─ plotframes/<namespace>/<name>.json  # plot frames (CR-35): { formatVersion, plotFrame }
└─ titleblocks/<namespace>/<name>.json # title blocks (CR-35 step 7): { formatVersion, titleBlock }; a plot frame holds copies
                                       # of the blocks it places, so a project never needs the library to draw a page
```

Part files use the same `Part` format as project `parts/` ([04-domain-model.md](04-domain-model.md));
`sourceLibrary` is only written in project copies. Library roots resolve in priority order:
**project `parts/` > user/company libraries > bundled base library** (`library/`, id `dcad.base`,
content CC-BY-SA 4.0). The first library that has an id wins; a different copy in a lower-priority
library is reported. Invalid parts are skipped and reported, never fatal. There are no built-in parts (ADR 0023 §3):
splices, ground points, inline connectors and temporary devices are devices with no part, made of functions.

A symbol file holds `id`, `description`, `graphics`, `pins` (`id`, `position`, `outward`), `anchors` (`name`, `point`,
`hAlign`), `revision` and, in project copies, `sourceLibrary`. A part's pins carry a `role` (`signal`, `power`,
`ground`, `canH`, `canL`, `linBus`, `shield`, `notConnected`, `other` - what the pin carries; was `function`). A part
lists the function blocks it is made of in `functions` (ADR 0023 §2, §8):

```json
"functions": [
  { "id": "coil", "type": "dcad/coil",
    "points": [ { "point": "A1", "port": "P", "pin": "86" }, { "point": "A2", "port": "P", "pin": "85" } ],
    "values": { "coilVoltage": "12" } },
  { "id": "ls2", "type": "dcad/io-pwm", "name": "OUT_LS_02", "points": [ { "point": "Q", "port": "X1", "pin": "24" } ],
    "values": { "maxCurrent": "2" }, "alternatives": [ "dcad/io-do-ls" ], "symbol": "acme.ecu/ls-out" }
]
```

`name` (the maker's piece or channel name), `values` (the block's fields, base-unit numbers), `alternatives` (other blocks
of the same points the piece may be configured as) and `symbol` are optional; with no `symbol` the function is drawn by the
first symbol of its block (the project's copies first, then the libraries in priority order), and that symbol is embedded
with the part. A part that lists no function and whose group starts with exactly one block of as many points as the part
has pins has that one function (the one-block rule: id = the block's name, points in pin order, values = the part's
`properties` of the block's fields) - a fuse or a lamp is written as pins and values only. `internalLinks` hold only
the bridges no block gives; a link a block of the part gives is an error (`PART_LINK_FROM_FUNCTION`), as is an
alternative that does not take the function's points (`PART_FUNCTION_ALTERNATIVE_POINTS`).

Symbols resolve in the same priority order as parts. A function's points must be points its block accepts, and a symbol
it names must be of its block with every pin that is not `optional`; a symbol's I/O kind and its group in a list are
those of the block it draws (`function`, ADR 0023 §8 - symbol files have no `category` and no pin `ioKind`); a library
part that breaks this, or names a symbol no library has, is skipped and reported.

### 7.1 Quantities and attributes (CR-19)

A number attribute names its **quantity** (Core `Quantities`: `current`, `voltage`, `power`, `resistance`,
`capacitance`, `inductance`, `frequency`, `charge`, `energy`, `time`, `length`, `area`, `temperature`, `mass`,
`pressure`, `rotationalSpeed`, `ratio`), never a unit. Its value is written as invariant numbers in the quantity's base
unit - A, V, W, Ω, F, H, Hz, Ah, Wh, s, mm, mm², °C, g, bar, rpm, % - several joined by `/`:

```json
"attributes": { "rating": "20", "coilVoltage": "12/24", "capacitance": "0.0000001" }
```

`properties.json` at a library's root (named `attribute-defs.json` before ADR 0023): `{ "key", "type": "number|text|choice", "quantity"?, "displayUnit"?, "names",
"required", "choices" }`. A definition does not say who uses it (ADR 0023 §8): a product group's `properties` list the fields
of the whole item, a function block's `properties` (`library/functions/*.json`, with its `links` by point name) the fields
of one piece, which a part function fills in its `values`. A part may bring its own definitions for keys no library defines
(`ownAttributes`, same shape) and list the text fields its placed symbols show (`shownTexts`, §7.2). A template names the
quantity of its value (`template.quantity`). The keys every library shares (`rating`, `ratedCurrent`, `power`, `voltage`,
`capacity`, `coilVoltage`, `contactRating`, `resistance`, `capacitance`) are known in code, so a project reads with its
units where its libraries are not installed. Files written before CR-19 (`ratingA`, `ratedCurrentA`, `powerW`,
`capacityAh`, `unit`, values with a unit) are read under the new keys and written back in this form.

A function block's optional `startsIn` is the product group a part or device made of it starts in, for a block no product group
lists among its starting `functions` (an NC contact starts in `electrical/relays`). The tag letter of a new device is the `tagPrefix` of
that group or of the nearest group above it.

Its optional `connection` (`connector`, `stud`, `blade`, `solder`, `flyingLead`) is what a wire lands on at a device of this block that has no
part; left out, a connector. A device in `devices.json` may say `connection` itself, for as long as it has no part (CR-54).

`symbol-groups.json` at a library's root (CR-40): `groups` (`id` `namespace/name`, `parent` a group id or `/`, `names`, `order`), `functions`
and `symbols` (group id by function type id / symbol id), `hidden` (symbol ids). The libraries' files lie over each other, the
highest first, a group field by field; rules in [symbol-groups.md](ui/schematic/items/symbol-groups.md) §2. Never in a project.

### 7.2 Texts of a placed symbol (CR-19)

A symbol in a sheet file may hold `texts`: by text field, only what differs from the field's default -

```json
"texts": { "tag": { "at": { "x": 12.5, "y": -5 }, "rotation": 90, "style": { "height": 3.5, "color": "#C00000", "bold": true } }, "attr:power": { "shown": true, "vertical": true }, "pin.number:X1.1": { "shown": false } }
```

Fields: `tag`, `value`, `description`, `part`, `manufacturer`, `location`, `attr:<key>`, `pin.number:<port>.<pin>`,
`pin.name:<port>.<pin>`; an unknown field is kept and not drawn. A symbol sits a field at its anchor `label.<field>`
(`label.tag`, `label.attr:power`) when it has one. A text moved by hand keeps `at`: its centre in the symbol's own drawing
(millimetres from the insertion point, before the symbol is turned or mirrored), so a turned symbol takes it along and the
text stays upright. The `dcad.ui.text.*` extension keys of earlier files and the first form's page offsets (`x`, `y` beside
`shown`) are read and dropped - an offset on the page cannot follow a turn, so those texts go back to their default places;
which line showed is kept.

CR-21: a text may also hold `rotation` (90 / 180 / 270, counter-clockwise on the page; it does not turn with the symbol -
`"vertical": true` of earlier files reads as 90) and `style` - `{ "height", "font", "color": "#RRGGBB", "bold", "italic", "frame", "mask" }`,
each optional. A missing member comes from the part (`textStyles` by field, then by kind), then from the project
(`settings.drawing.textStyles` by kind: `tag`, `property`, `pin.number`, `pin.name`), then from the drawing's built-in look. A
height out of 0.5…50 mm or a colour not in `#RRGGBB` is dropped when read. Fonts are the app's built-in ones (`Inter`); an
unknown name is kept and drawn in the default font.
