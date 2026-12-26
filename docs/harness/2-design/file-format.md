# Harness - project files

Layer 2 of the harness design ([README](../README.md)). How the data of [domain-model.md](domain-model.md) is saved. The
project file format is `docs/05-file-format.md` (ADR 0004); this file lists only what the harness adds or changes there.
Status: **approved at G2, 2026-12-25** (D-H68). Changed 2026-12-26 (D-H87…D-H101).

## 1. Rules that stay

- Format version stays **1**, changed in place with no migrator, until the first release (CR-04). Every new field is
  optional, so every project saved today opens unchanged and saves byte for byte the same if nothing harness-related changed.
- Deterministic JSON (`docs/05-file-format.md` §2): maps sorted by key, optional values left out, LF. **Lists whose order
  means something keep it**: the terminals on a stud (stacking order).
- Derived data is never written (paths, lengths, bundle diameters, a wire's computed harness, runs).
- Extension data on every new object (`ext`, ADR 0013), kept when the plugin is missing.

## 2. `harnesses/<harness-id>.json`

One file per harness with its topology, named by the harness id (as today).

```json
{
  "formatVersion": 1,
  "id": "…-0006-…01",
  "tag": "A30-W",
  "name": "Cabinet A30 wiring",
  "partNumber": "M24-A30-W",
  "cabinet": "…-0001-…30",
  "color": "BU"
}
```

| Key | Change |
|---|---|
| `topology` | **Optional** (today required): left out = a harness with no topology (D-H25) |
| `cabinet` | New: device id of the cabinet the harness belongs to |
| `color` | New: colour code for *Colour by harness* |
| `topology.nodes[].kind` | New value `entry`, with new keys `cabinet` (device id) and `insideLengthMm?`; `grommet`, `fixing`, `label` go (no project uses them) |
| `topology.segments[].bends` | New, optional: points in drawing order |
| `topology.segments[].draft` | New, optional: `true` while the length is the draft's |
| `topology.segments[].items` | New, optional, sorted by `atMm`, then id: `[ { "id", "group": "electrical/harness/fixing/label", "atMm": 120, "part"?, "text"?, "ext"? } ]` |
| `topology.segments[].protections[]` | New `id`, `group` (in place of `kind`), `ext?` (D-H97) |
| `topology.measures` | New, optional: `[ { "id", "a", "b", "mm" } ]`, distances taken on the machine |
| `topology.tables` | New, optional: `{ "<device id>/<port>": { "x", "y" } }`, tables moved by hand |
| `topology.tableShown` | New, optional: `{ "<device id>/<port>": false }`, only the ends that differ from the rule (D-H80) |
| `display` | New, optional: `{ "hidden": ["info", "conduit"], "columns": { "seal": true }, "sheets": 3 }`, sorted, only what differs from the default; a name dcad does not know is kept (D-H82) |

## 3. `devices.json`

```json
{
  "tag": "GP1",
  "harnessConnectors": [
    {
      "port": "P",
      "tag": "GP1.P",
      "direct": [
        { "id": "1", "pin": "1", "wires": ["…-0003-…11", "…-0003-…12"], "terminal": "te/34149", "node": "…-0008-…07" },
        { "id": "2", "pin": "1", "wires": ["…-0003-…31"] }
      ]
    }
  ]
}
```

| Key | Change |
|---|---|
| `harnessConnectors[]` | Also written for connection devices (splice, ground point, inline connector, wire end) once they hold data |
| `harnessConnectors[].direct` | New, terminals without a housing, on a stud in stacking order: `id`, `pin`, `wires` (wire ids, sorted), `terminal?`, `node?`, `ext?` |
| `builtIn`, `contactSize` | New on a device, optional (D-H92, D-H88) |
| `plugIn` | New on a device: `{ "holder": "<device id>", "slot": "3" }` |
| `parent` | Unchanged key; it now means the cabinet the device is put in |

## 4. `wires.json`

| Key | Change |
|---|---|
| `endA`, `endB` | New, each optional: `{ "stripLengthMm"?, "allowanceMm"?, "insideLengthMm"?, "entryNode"? }` |
| `serviceLoopMm`, `ownLengthMm` | New, optional; `lengthOverrideMm` stays what its name says (D-H90) |
| `number` | May repeat on the pieces of one run (HADR-0002); the file stays sorted by number, then id |

## 5. `sheets/<sheet-id>.json`

| Key | Change |
|---|---|
| `placements` | New on a `formboard` page: `[ { "report", "shown"?, "x"?, "y"?, "fromRight"?, "fromBottom"?, "columns"?, "ext"? } ]`, sorted by report; empty when nothing was decided (D-H77) |

## 5a. `cables.json`

| Key | Change |
|---|---|
| `ownLengthMm` | New, optional |
| `shieldA`, `shieldB` | Removed (no project uses them); the shield is the `SH` core (D-H44) |
| `endA`, `endB` | New, each optional: `{ "sheathStripMm"?, "sheathEndNode"?, "entryNode"? }` |

## 6. Library files (`library/parts/…`, `functions/dcad.json`)

| Key | Change |
|---|---|
| port `kind` | New value `terminal` (terminal blocks, screw terminals) |
| port `side` | New: `inside` / `outside` on a bulkhead part's ports |
| port `contactSize`, `maxTerminals` | New on ports without a housing |
| part `slots` | New: `[ { "id": "3", "pins": ["S3.1", "S3.2"], "accepts": ["electrical/protection/fuse"] } ]` |
| part `splice` | New section: `{ "csaMaxMm2": 6, "wiresMax": 8 }` for splice sleeves |
| part `protection`, `gland` | New sections: `{ "diaMinMm", "diaMaxMm" }` (its kind is its product group), `{ "clampMinMm", "clampMaxMm", "thread" }` |
| function type `dcad/wire-end` | New built-in block with one point `1`, like `dcad/splice` (Core `FunctionTypes`) |

A project embeds the parts and function types it uses (ADR 0012, ADR 0023 §3), so these keys also appear in its
`parts/` folder.

## 6a. `project.json`

| Key | Change |
|---|---|
| `settings.harness` | New, optional: `stepMm`, `draftMm`, `spareWire`, `spliceOffsetMm`, `protectionGapMm`, `labelReachMm`; a value left out is dcad's own (D-H74). The end allowance, the bundle factor and the segment tolerance stay where they are today; the end allowance of a new project is 50 mm, a project that has 30 keeps it |
| `settings.harnessDisplay` | New, optional: as `display` of a harness, for every harness with none of its own (D-H82) |

Revision keys (`revisions[].harnessFingerprints`) come with releases, after v1 (D-H52).

## 7. Golden files and samples

`samples/headlamp.dcad` has two harnesses with topologies and does not change. `samples/machine-24v.dcad` gets its three
harnesses when the work reaches it (vision-scope §5); its golden files change then, through `DCAD_UPDATE_GOLDEN=1`, never by
hand. The JSON schemas in `schemas/v1` are updated with the same commit as the mapper.
