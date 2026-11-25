# 14 — Library Format and Sharing

## 1. Library on disk

```
my-company-lib/
├─ library.json                 # manifest
├─ parts/<mfr-slug>/<mpn-slug>.json
├─ symbols/<namespace>/<id>.json  # shared symbols (optional, ADR 0018)
├─ plotframes/<namespace>/<name>.json  # plot frames: page format, title blocks, drawn elements (optional, CR-35)
├─ titleblocks/<namespace>/<name>.json # title blocks a plot frame places (optional, CR-35 step 7); packaged with the rest
└─ images/                      # pictures, face drawings (optional)
```

`library.json`
```json
{
  "formatVersion": 1,
  "id": "com.example.auto-lib",
  "name": "Example Automotive Library",
  "version": "1.3.0",
  "author": "Example Ltd.",
  "license": "Proprietary - internal use"
}
```

Each part file carries `revision` (integer, +1 on every saved change) and `provenance`.

## 2. Sharing levels

| Level | Mechanism |
|---|---|
| 1. Inside a project | Used parts are **copied into the project's `parts/` folder** (ADR 0012). Projects open anywhere. |
| 2. Package | **`.dcadlib`** = zip of a library folder. `Library ▸ Export / Import`. |
| 3. Team / company | Library sources in **Library Manager**: local/network/synced folder (read-only for most users), or a git repository (history, review via PR). |
| 4. Community | `dcad-library` GitHub repo (CC-BY-SA 4.0); CI validates schema, duplicates, completeness; reviewers mark `verified`. Library Manager downloads packages via an `index.json` (name, version, URL, SHA-256). |
| 5. Later | Read-only database library plugin (SQL Server/PostgreSQL/ODBC). |

## 3. Resolution and updates

- Priority: **project > the user's library sources in their listed order > bundled > built-in parts**
  (ADR 0019). Sources are folders listed in the app settings; the first start creates the writable *My library*
  (`<Documents>/dcad/Library`, id `user.local`); a source added later is listed first, so a company library
  outranks the personal one unless the user reorders. A source is read-only when the user locks it or its folder
  cannot be written; the bundled library always is. UI shows the source of each part
  ([ui/schematic/items/library.md](ui/schematic/items/library.md)).
- A part may be a **template** for symbol-first drawing and yield derived parts per value
  ([ui/schematic/items/symbol-first.md](ui/schematic/items/symbol-first.md)); a derived part in a project is
  outdated when its template has a newer revision.
- Same `PartId` with different content in two sources → warning.
- The project copy records the source library id and `revision`. When the source has a newer revision,
  dcad shows "update available"; **Update from library** shows a diff (pins added/removed/renamed,
  attributes) and applies only on confirmation. Wires on removed pins are reported, never silently deleted.
- **Promote to library**: moves a temporary/project part into a personal or company library.

## 4. Safety rules

- Import of `.dcadlib`: validate every path (no `..`, no absolute paths — "zip slip"), size limits,
  schema validation before anything is written.
- Parts whose `provenance.license` is restricted cannot be exported to a community package.
- Downloaded packages are verified against the SHA-256 in the index.

## 5. Search index

Until a measured library misses the search budget (10 000 parts filtered in under 50 ms, D-41), the catalog is
filtered in memory and no index is built. Then: a SQLite database in the user cache dir indexes all library sources (id, MPN, manufacturer,
category, description, attributes) for fast search. It is **never** the source of truth and is
rebuilt automatically when files change (ADR 0011).
