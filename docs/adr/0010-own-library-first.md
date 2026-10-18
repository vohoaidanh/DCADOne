# ADR 0010 — Own component library first, vendor importers later

- Status: Accepted (2026-10-18)

## Context
There is no common open standard for harness component libraries. Industrial vendors mostly ship
EPLAN EDZ; automotive connector vendors ship PDFs, DXF/DWG and STEP; KBL/VEC carry part data in
exchanged harness files. Vendor content often has usage restrictions.

## Decision
Build dcad's own open library format (JSON per part, see [04-domain-model.md](../04-domain-model.md))
and a small bundled base library now. Importers come later as plugins, in this order:
Excel/CSV with column mapping → KBL/VEC part extraction → EPLAN EDZ (part data first) →
AutoCAD Electrical catalogs/symbols. Every imported part records `provenance` (source + license)
so restricted content is never exported to the community library.

## Consequences
+ No dependency on undocumented formats in v1; clean licensing.
− Users enter parts manually (helped by the connector wizard and temporary parts) until importers exist.
