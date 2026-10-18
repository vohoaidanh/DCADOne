# ADR 0013 — Plugin extension data and plugin-owned collections

- Status: Accepted (2026-10-18)

## Context
Domain plugins (automation, panel layout, company-specific tools) need to attach data to core
entities (e.g. terminal level on a pin, mechanical placement of a device) and to store their own
entities (rails, ducts). Adding this after the file format is frozen would require migrations of
every project.

## Decision
- Every core entity (Device, Pin overrides, Wire, Cable, HarnessConnector, Sheet, SymbolInstance,
  Harness, Node, Segment, Part) has `Ext: ImmutableDictionary<string, JsonNode>` keyed by
  `<pluginId>.<typeName>`; each value carries its own `schemaVersion`.
- Plugins may own collections stored as files under `ext/<pluginId>/` in the project folder.
- Typed access via `IExtensionDataType<T>`; raw `JsonNode` is kept for unknown keys.
- **Unknown extension data and `ext/` folders are preserved byte-for-byte semantically on save**
  (re-serialized deterministically) and reported as "data from plugin X (not installed)".

## Consequences
+ Domains can be added without core format changes; projects never lose plugin data.
− Core cannot validate unknown data; plugins must ship schemas and migrations.
