# Harness - plan

Delivery of the harness ([README](README.md)): steps `H0`…`H10`, each a set of changes from
[model-changes.md](2-design/model-changes.md) (`MC-nn`), the layer-3 area files it needs, and when it is done. Status:
**draft 2026-12-23 written ahead of G1…G3 at the owner's request; waits for G4.** Code starts after G4 (README, Gates).

## Rules for every step

- Before a step's code: its area files are written and approved (G3). A step changes no area that is not approved.
- Core and Engine test-first; zero warnings; `dotnet format` clean; architecture tests green; en + vi strings.
- Each model change lands with its file mapping and schema (MC-55) in the same commit; golden files only through
  `DCAD_UPDATE_GOLDEN=1`.
- A small slice runs its related tests; the full suite runs at the end of each step; timing tests run alone.
- At the end of a step: the agent runs the step's scenarios through `WholeAppRun` (en, vi), screenshots go to
  `docs/ui/shots/H<n>/`, and the owner's gate row in [acceptance.md](acceptance.md) is filled by the owner.

## Steps

| Step | What | Changes | Areas (layer 3) | Done when |
|---|---|---|---|---|
| **H0** | Model ground | MC-01, MC-02, MC-03, MC-05, MC-14, MC-32, MC-09, MC-10, MC-11, MC-12, MC-55, MC-57 | - | Old projects open and save unchanged; every new field round-trips; validator cases of domain-model §12 pass |
| **H1** | Runs and inline connectors | MC-06, MC-21, MC-24; inline mark symbol (MC-56) and its drawing (MC-54) | assignment (part), schematic-side (part) | A wire and a cable split and join back in one step each, undo exact; numbers per run; the mark on the page |
| **H2** | Harnesses and assignment | MC-20, MC-22, MC-23, MC-30 (cabinets), MC-31, MC-40; module skeleton (MC-53: workspace, navigator, Assignment table, harness properties); *Colour by harness* (MC-54); DrcHarness with its first rules (MC-50: unassigned, between harnesses) | assignment, cabinets, schematic-side | Scenario A-02 steps 1-3 on `machine-24v`: harnesses made, ends assigned, wires between harnesses fixed |
| **H3** | Ends | MC-28, MC-42 (housing, terminal, seal), MC-04 + MC-27 (rings), MC-07 + MC-25 (spare wires), MC-08 + MC-26 + MC-43 (slots); library parts (MC-56) | connectors, library | Connector charts with auto-fill; a stud's table; a fuse box with slots; a spare wire, all in tests and on screen |
| **H4** | Cables | MC-30 (put in cable), cable and core tables, gland proposal (MC-42) | cables | A 7-core cable and a CAN cable through X20, with shield choices |
| **H5** | Topology and paths | MC-29 (topology edits, draft), MC-41, MC-51; the topology document | topology, routing | A harness laid out, every wire with a path and cut length, bundle diameters shown; a harness with no topology with its wire table |
| **H6** | Protection and fixing | MC-29 (protections), MC-42 (protection size) | protection | Tape, conduit, sleeve, heat-shrink on segments with offsets; clips and grommets |
| **H7** | Direct entry | Harness view: *Add connector*, *Add wire*, paste a wire list | direct-entry | Scenario A-03 (extension harness B7 with no page) |
| **H8** | Checks | The rest of MC-50 (HR-91, HR-92), each with its fix | checks | Every rule's test; a click on an issue shows it on page or topology |
| **H9** | Shop documents | MC-13, MC-44 reports, the harness drawing on a plot frame (Formboard sheet), markers and labels, the overview, release, CLI export | outputs, harness-drawing | Scenario A-04: the shop prints of one harness, on A3, from data only |
| **H10** | Add-ons, size, the trial drawing | MC-52 (Sdk view + test add-on), performance tests (architecture §6), `machine-24v` harnesses in its golden files | - | Scenarios A-01, A-05, A-06; the owner's acceptance run |

## Order and why

- H0 first: everything stands on the model, and old projects must keep opening.
- H1 before H2: assignment proposes inline connectors as its fix, so they must exist; the number rule must change first.
- H2 before H3: charts are per harness end of a harness.
- H3 before H5: the topology places ends; H4 between them because cables are counted in bundles.
- H8 is not last by accident: each step adds the checks it needs (H2 its two); H8 completes the list.
- H9 after H5: the drawing needs the topology and lengths.
- H10 measures a finished whole.

## Not in this plan (by decision)

HR-107 (changes since release, D-H20), HR-108 (tiled printing), HR-112 (company part codes, Q-H03), HR-127 (editing
variants, wire list import, cost), HR-125 (the 1:1 formboard: an add-on).
