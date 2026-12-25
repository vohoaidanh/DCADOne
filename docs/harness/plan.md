# Harness - plan

Delivery of the harness ([README](README.md)): steps `H0`…`H9`, each a set of changes from
[model-changes.md](2-design/model-changes.md) (`MC-nn`), the layer-3 area files it needs, and when it is done. Status:
**approved at G4, 2026-12-25** (D-H78). H0 starts after the owner has signed the Schematic (S9) and the changes of D-H78 are in.

## Rules for every step

- Before a step's code: its area files are written and approved (G3). A step changes no area that is not approved.
- Core and Engine test-first; zero warnings; `dotnet format` clean; architecture tests green; en + vi strings.
- Each model change lands with its file mapping and schema (MC-55) in the same commit; golden files only through
  `DCAD_UPDATE_GOLDEN=1`.
- A small slice runs its related tests; the full suite runs at the end of each step; timing tests run alone.
- At the end of a step: the agent runs the step's scenarios through `WholeAppRun` (en, vi), screenshots go to
  `docs/ui/shots/H<n>/`, and the owner's gate row in [acceptance.md](acceptance.md) is filled by the owner.

## Steps

Re-cut 2026-12-25 for the Harness Studio (D-H48), as the agent proposed and the owner approved ("như đề xuất của bạn"): the
Studio needs a harness's drawing from its first part, so assignment (old H2) and topology and paths (old H5) are one step,
and the steps after it move up by one.

| Step | What | Changes | Areas (layer 3) | Done when |
|---|---|---|---|---|
| **H0** | Model ground | MC-01, MC-02, MC-02a, MC-02b, MC-03, MC-05, MC-14, MC-32, MC-09, MC-10, MC-11, MC-12, MC-55, MC-57 | - | Old projects open and save unchanged; every new field round-trips; validator cases of domain-model §12 pass |
| **H1** | Runs and inline connectors | MC-06, MC-21, MC-24; inline mark symbol (MC-56) and its drawing (MC-54) | assignment (part), schematic-side (part) | A wire and a cable split and join back in one step each, undo exact; numbers per run; the mark on the page |
| **H2** | **Harness Studio**: harnesses, placing is assigning, Quick start, topology and paths | MC-20, MC-22, MC-23, MC-30 (cabinets), MC-31, MC-40, MC-29 (topology edits), MC-41, MC-41a, MC-41b, MC-51; the Properties window that can stay open (MC-53a, its CR in `docs/ui` first); module skeleton (MC-53: workspace, the Studio page with its extension points - HADR-0008 -, the list of harnesses (AS-00), the Assignment table as a view); *Colour by harness* (MC-54); glands with the wires through them (MC-29b) | assignment, cabinets, topology, routing, schematic-side | Scenario A-02 on the demo machine: *Generate all* and by hand; every wire routed with its cut length; bundle diameters; the operation counts of studio-proposal §5 or fewer |
| **H3** | Ends | MC-28, MC-42 (housing, terminal, seal), MC-29a (where a signal branches), MC-04 + MC-27 (rings), MC-07 + MC-25 (spare wires), MC-08 + MC-26 + MC-43 (slots); library parts (MC-56) | connectors, library | Charts with *Auto-fill* and choice groups (CN-04a); a stud's rings; a fuse box with slots; a spare wire |
| **H4** | Cables | MC-30 (put in cable), cable and core tables, gland proposal (MC-42) | cables | A shielded cable through the wall connector and a CAN pair, counted by their outer diameter in bundles |
| **H5** | Protection and fixing | MC-29 (protections), MC-42 (protection size) | protection | Protections dropped or *Protect all*, sized from the bundle, short of the connectors; clips, grommets and labels on bundles |
| **H6** | - | Direct entry left v1 (D-H70). The number stays free so that the others keep theirs | - | - |
| **H7** | - | Design rules left v1 (D-H66): an add-on after it, MC-50. The number stays free so that the others keep theirs | - | - |
| **H8** | Shop documents | MC-44 reports, the harness sheet with its paper, title block and tables (MC-12, HD-09, HD-10; the plain sheet is there from H2), marked wires (HD-07), cut list, continuity test and markers in one prints window (OU-00) with CSV, the overview (OU-02), CLI export | outputs, harness-drawing | Scenario A-04: the shop prints of one harness, on the paper chosen, from data only |
| **H9** | Add-ons, size, the trial drawing | MC-52 (Sdk view + test add-on), MC-52a (what an add-on adds to the Studio), a test rule that reads `HarnessNeeds` (MC-50's proof), performance tests (architecture §6), the demo machine and `machine-24v` harnesses in golden files | - | Scenarios A-01, A-05, A-06; the owner's acceptance run |

## The slices of H2

H2 is the largest step. It is built in four slices, each one something the owner opens and tries before the next:

| Slice | What can be done in the app |
|---|---|
| **H2 a** | The Harness workspace with the list of harnesses; *Generate all* on the demo machine; the drawing on its sheet with the project's title block, connector tables, paper |
| **H2 b** | Work on the drawing: select one or many, drag, turn, bend, *Tidy*, lengths typed, pasted, measured; paths, cut lengths, bundle diameters; *Show*; the Properties window |
| **H2 c** | What belongs where: parts placed, moved to another harness, merged, a harness cut at a place, inline connectors; *Colour by harness* and the mark on the schematic |
| **H2 d** | Cabinets: the wiring inside, the wall, glands and the wires through them, mm inside |

## Order and why

- H0 first: everything stands on the model, and old projects must keep opening.
- H1 before H2: the Studio offers an inline connector as the fix for a wire between harnesses, so it must exist; the number
  rule must change first.
- H2 holds the Studio, assignment and the topology together: in the Studio a harness is built on its drawing.
- H3 after H2: charts are per connector of a harness on its drawing.
- H4 before H5: cables are counted in bundles, and protections are sized from bundles.
- What is missing or does not fit (`HarnessNeeds`) grows with each step: lengths and routing in H2, ends in H3, cables in H4.
- H8 after H2…H5: the sheet needs the drawing, lengths, parts and protections.
- H9 measures a finished whole.

## Not in this plan (by decision)

HR-105 and HR-107 with MC-13 (versions of a harness, D-H52), HR-90 and HR-92 with MC-50 (design rules, D-H66), HR-128 (options, D-H67), HR-108 (tiled printing), HR-112 (company part codes, Q-H03), HR-127 (editing
variants, wire list import, cost), HR-125 (the 1:1 formboard: an add-on).
