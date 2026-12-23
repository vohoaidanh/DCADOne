# HADR-0007 - The harness is a module; its derived data is the Engine's; add-ons read an Sdk view

**Status:** Proposed (2026-12-23) by the agent; waits for G2. Follows ADR 0016 (modules), ADR 0013 (extension data) and the
owner's D-H06 (the 1:1 formboard is an add-on).

## Context

The harness needs screens of its own (topology, tables), but its results are also needed elsewhere: the schematic colours
wires by harness, DRC checks harness rules, reports print shop tables, an add-on draws the formboard. If the module
computed the assignment and paths itself, every other reader would need the module, and modules must not reference each
other.

## Decision

1. **`Dcad.Modules.Harness`** is a module like Schematic and Library: workspace, documents, navigator, ribbon, property
   sections, dialogs, tools. It holds no rule of the model.
2. **Derived harness data is the Engine's** (`Dcad.Engine.Harness`: assignment, routes, lengths, bundles, proposals),
   cached per snapshot in `DerivedModel`. Any module, plugin or the CLI reads it there.
3. **Harness checks are a built-in plugin of their own**, `Dcad.Plugins.DrcHarness`, beside `DrcBasic`.
4. **Add-ons read `Dcad.Sdk.Harness.HarnessView`**, an immutable view made from the Engine, so the Engine's types can change
   without breaking an add-on.
5. Cross-module actions go by command name and the Sdk selection, as today.

## Consequences

- The schematic's *Colour by harness* and DRC work with the Harness module not loaded.
- `dcad-cli` can export harness tables (HR-106) with no UI.
- One more module and one more plugin in `BundledModules`.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Harness logic inside the module | Schematic, DRC, CLI and add-ons could not use it without referencing the module |
| Harness rules in `DrcBasic` | One plugin for two areas; the harness texts and tests would mix with the schematic's |
| Add-ons read Engine types directly | Every Engine change would be a breaking change for add-ons |

## References

ADR 0013, ADR 0016; D-H06; HR-106, HR-124, HR-126; [architecture.md](../2-design/architecture.md).
