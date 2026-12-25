# HADR-0007 - The harness is a module; its derived data is the Engine's; add-ons read an Sdk view

**Status:** Accepted at G2, 2026-12-25 (D-H68); proposed 2026-12-23 by the agent. Follows ADR 0016 (modules), ADR 0013 (extension data) and the
owner's D-H06 (the 1:1 formboard is an add-on).

## Context

The harness needs screens of its own (topology, tables), but its results are also needed elsewhere: the schematic colours
wires by harness, DRC checks harness rules, reports print shop tables, an add-on draws the formboard. If the module
computed the assignment and paths itself, every other reader would need the module, and modules must not reference each
other.

## Decision

1. **`Dcad.Modules.Harness`** is a module like Schematic and Library: workspace, documents, navigator, ribbon, property
   sections, dialogs, tools (HADR-0008). It holds no rule of the model.
2. **Derived harness data is the Engine's** (`Dcad.Engine.Harness`: assignment, routes, lengths, bundles, proposals),
   cached per snapshot in `DerivedModel`. Any module, plugin or the CLI reads it there.
3. **Design rules of a harness are an add-on of their own**, never part of the module or of `DrcBasic`; it comes after v1 (D-H66). What is
   missing or does not fit is not a check but Engine data (`HarnessNeeds`).
4. **Add-ons read `Dcad.Sdk.Harness.HarnessView`**, an immutable view made from the Engine, so the Engine's types can change
   without breaking an add-on.
5. Cross-module actions go by command name and the Sdk selection, as today.

## Consequences

- The schematic's *Colour by harness*, and a rule add-on, work with the Harness module not loaded.
- `dcad-cli` can export harness tables (HR-106) with no UI.
- One more module in `BundledModules`.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Harness logic inside the module | Schematic, DRC, CLI and add-ons could not use it without referencing the module |
| Harness rules in `DrcBasic` | One plugin for two areas, and rules that are not settled yet in the part everyone gets |
| Add-ons read Engine types directly | Every Engine change would be a breaking change for add-ons |

## References

ADR 0013, ADR 0016; D-H06; HR-106, HR-124, HR-126; [architecture.md](../2-design/architecture.md).
