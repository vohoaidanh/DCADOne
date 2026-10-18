# ADR 0004 — Project format: folder of deterministic JSON files

- Status: Accepted (2026-10-18)

## Context
Open-source collaboration needs git-friendly, diffable, documented files. Earlier discussion
showed YAML examples.

## Decision
JSON (System.Text.Json, JSON Schema validation) instead of YAML: fewer parsing ambiguities, no
extra dependency, schema tooling. A project is a `.dcad` folder split into project/devices/wires/
sheets/harnesses/parts files, written deterministically, with integer `formatVersion` and migrations.
Details: [05-file-format.md](../05-file-format.md).

## Alternatives considered
- **XML**: mature XSD tooling, same family as KBL/VEC, familiar to EPLAN/QElectroTech users. Rejected
  because attribute-vs-element choices add inconsistency, `XmlSerializer` is reflection-heavy (weak with
  trimming/AOT), diffs are noisier, and KBL/VEC need a dedicated mapper anyway (our model differs).
  XML is used where it belongs: KBL/VEC import/export.
- **YAML**: readable but ambiguous parsing (`no` → false) and an extra dependency.
- **S-expressions** (KiCad, LibrePCB): compact but custom parser, no standard schema tooling.
- **Database as project storage**: not diffable/mergeable in git; commercial tools (Capital, E3,
  SOLIDWORKS Electrical) use it for multi-user servers — not a v1 need. SQLite is used only as a
  rebuildable library index (ADR 0011).

Precedent: Horizon EDA (JSON + SQLite index), KiCad (`.kicad_pro` is JSON), LibrePCB (text + SQLite cache).
The format is isolated in `Dcad.IO.Project`; switching before 1.0 would only touch that module.

## Consequences
+ Clean diffs and merges; external tools can read/write projects.
− Folder is less convenient to e-mail → optional zipped `.dcadz` later.
