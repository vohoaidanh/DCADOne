# 05 — Project File Format v1

License of this specification: CC-BY 4.0. See ADR 0004.

## 1. Layout

A project is a **folder** with the extension `.dcad`:

```
MyBus.dcad/
├─ project.json            # meta, settings, options, configurations
├─ devices.json            # all devices (sorted by tag)
├─ wires.json              # all wires (sorted by number, then id)
├─ cables.json             # multi-core cables (sorted by tag)
├─ networks.json           # CAN/LIN/Ethernet networks (sorted by name)
├─ ext/<plugin-id>/        # plugin-owned collections (ADR 0013), preserved even if plugin is missing
├─ sheets/
│  └─ <sheet-id>.json      # one file per sheet, named by stable id (number/title inside)
├─ harnesses/
│  └─ <harness-id>.json    # harness + its topology, named by stable id
├─ parts/                  # custom parts + embedded copies of used library parts (ADR 0012)
│  └─ <mfr-slug>/<mpn-slug>.json
├─ .autosave/              # autosave snapshots (ignored by git)
└─ .backup/                # last K saved versions (ignored by git)
```

Files are named by **stable ids**, not by tags/titles, so renaming a sheet or harness never
renames files (clean git history). A generated `.gitignore` excludes `.autosave/` and `.backup/`.

Why a folder: smaller diffs and fewer merge conflicts. A zipped single-file variant (`.dcadz`)
may be added later for e-mailing.

## 2. Serialization rules (deterministic)

- UTF-8, no BOM, LF line endings, 2-space indent, trailing newline.
- Property names `camelCase`; enums as `camelCase` strings.
- Collections sorted by a stable key (stated per file) so re-saving an unchanged project yields
  byte-identical files.
- Numbers: invariant culture; lengths rounded to 1e-4 mm on write.
- Omit null/default values.
- Every file starts with `"formatVersion": 1`.
- Entities may contain `"ext": { "<pluginId>.<type>": { "schemaVersion": n, ... } }`. Unknown `ext`
  keys and unknown `ext/` folders are kept and re-written deterministically (never dropped).
- Writing is atomic: write to temp files, then replace (never leave a half-written project).

## 3. Examples (synthetic)

`project.json`
```json
{
  "formatVersion": 1,
  "meta": { "name": "Demo headlamp circuit", "author": "dcad", "createdAt": "2026-10-18T00:00:00Z" },
  "settings": {
    "colorCodeSystem": "din",
    "wireNumbering": { "scheme": "sequential", "start": 1000 },
    "defaultWireEndAllowanceMm": 30,
    "bundleFactor": 1.25,
    "locationHarnessRules": [ { "location": "engine_bay", "harness": "W1" }, { "location": "dash", "harness": "W2" } ]
  },
  "options": [ { "code": "LED", "description": "LED headlamps" } ],
  "configurations": [ { "name": "Base", "options": [] }, { "name": "Premium", "options": ["LED"] } ]
}
```

`devices.json`
```json
{
  "formatVersion": 1,
  "devices": [
    {
      "id": "0192f7c4-0000-7000-8000-000000000001",
      "tag": "K3",
      "part": "bosch/0332019150",
      "description": "Headlamp relay",
      "location": "engine_bay",
      "parent": "0192f7c4-0000-7000-8000-000000000002",
      "harnessConnectors": [
        { "id": "0192f7c4-0000-7000-8000-0000000000a1", "port": "P", "tag": "K3.P", "housing": "te/1-1418479-1" }
      ]
    }
  ]
}
```

`wires.json`
```json
{
  "formatVersion": 1,
  "wires": [
    {
      "id": "0192f7c4-0000-7000-8000-000000000101",
      "number": "1023",
      "a": { "device": "0192f7c4-0000-7000-8000-000000000001", "port": "P", "pin": "87" },
      "b": { "device": "0192f7c4-0000-7000-8000-000000000003", "port": "X1", "pin": "1" },
      "csaMm2": 1.5,
      "color": "YE",
      "signal": "HEADLAMP_L"
    }
  ]
}
```

Sheet files contain symbol instances, wire graphics (vertices only; endpoints come from anchors),
labels, texts and free graphics, sorted by id.

## 4. Versioning and migration

- `formatVersion` is an integer, incremented on any breaking change.
- `Dcad.IO.Project` contains `IMigration { int From; int To; JsonNode Migrate(JsonNode) }` steps.
  Opening an older project runs migrations in memory; saving writes the current version.
  Opening a newer version than supported → refuse with a clear message (no partial read).
- JSON Schemas live in `schemas/v1/*.schema.json` and are validated in tests.

## 5. Library files

One JSON file per part, path `<manufacturer-slug>/<mpn-slug>.json`, same `Part` schema as
[04-domain-model.md](04-domain-model.md). Library roots resolve in priority order:
**project `parts/` > user/company libraries > bundled base library**.
