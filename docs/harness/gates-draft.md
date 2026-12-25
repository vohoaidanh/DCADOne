# Harness - the four gates, prepared for the owner

Status: **draft by the agent 2026-12-25**, kept up to date while the Studio mockups go on, so that nothing is forgotten when
the owner reviews (owner 2026-12-25: "đưa thông tin nháp cho G1-G4 để tránh bạn quên"). Each gate below is what the owner
approves, in one page: what it holds, what changed since it was written, what is still open, and the agent's advice. The
owner answers *approved* or comments; the agent then marks the layer approved in [README](README.md) and
[decisions.md](decisions.md).

Since the layers were written (2026-12-23) the way of working changed: the **Harness Studio** (D-H48) replaced the
table-first flow, placing became assigning (D-H47), Quick start proposes harnesses (D-H49). The changes the gates need for
it are listed per gate under *To update before the gate*; the agent makes them before asking.

## G1 - Layer 1, overview: the problem and the scope

**Approved 2026-12-25** (D-H51, and again D-H63). Between the two it changed the same day with the owner: marked wires in and versions out of v1 (D-H52), where a
signal branches (D-H53), the overview from the cabinet outwards (D-H54), marked wires as thin lines from pin to pin (D-H55),
the harnesses managed in the left panel (D-H56), dragging makes a branch longer or shorter (D-H57), work on the harness itself with tools and windows (D-H58), the right panel in
tabs (D-H59), nothing of the page on a print (D-H60), only what is needed
and no more steps for it (D-H61); making parts in the app later (D-H62); HR-142…HR-161 new, HR-103 rewritten, HR-105 and HR-107
after v1. The mockup (S1…S16) was looked at with it.

**Holds:** `1-overview/vision-scope.md` (the problem, one model with two ways in, users, what v1 does and leaves out, how
success is judged), `workflow.md` (the work from schematic to shop prints, and what a change does), `requirements.md`
(85 requirement rows `HR-xx`, each with a priority and how it is checked).

**Main points already decided:** D-H01…D-H31 (one model; a harness = what the shop makes; assignment per connector; runs
keep one number; studs shared by harnesses; topology optional; cabinets; two kinds of twisting; etc.).

**To update before the gate:**
- workflow.md steps 2, 3, 6: written as the Studio (one page; Quick start or placing parts; lengths; parts with Auto-fill),
  the table flow kept as the second way;
- vision-scope §5 *how success is judged*: add the measures the owner set - operations, page switches, time, steps to a
  finished harness - and today's numbers (studio-proposal §5, §10);
- requirements: new rows for Quick start (D-H49), choice groups (CN-04a), *Protect all* (PR-01a), the changes panel and the
  release snapshot (S7), lengths from a pasted table or a measured distance (S4), splitting a harness by an inline
  connector (S3).

**Open:** none in this layer once the updates are in.

**Advice:** approve after the updates; the scope has not grown beyond what the owner asked.

## G2 - Layer 2, design: the frame everything stands on

**Holds:** `2-design/domain-model.md` (concepts, stored data, invariants), `derived-data.md` (a wire's harness, runs, real
ends, paths, lengths, bundles), `file-format.md`, `architecture.md` (projects, modules, the Sdk view, caching, performance),
`model-changes.md` (40 changes `MC-nn` to today's code), the seven HADRs (inline connector splits wires; one number per
run; wire ends for spare wires; slots; topology optional; rings on studs; Harness module + Engine + DrcHarness + Sdk view).

**To update before the gate:**
- derived-data §3: D-H47 (a wire with no housing goes to the harness whose drawing holds both its ends; a gland placed on a
  drawing decides a wall wire);
- architecture: the Studio's extension points (studio-proposal §6 and §14: tools, windows, panel tabs, proposals, part sources, place behaviours, checks,
  layouts, table columns, drawing layers) as Sdk interfaces - a new **HADR-0008 Harness Studio extension points**;
- domain-model: `Segment.Bends`, `Topology.Tables` (already in §4), a connector end's chart (housing, terminal and seal per
  cavity), a ring terminal per wire end on a stud, a protection per segment, a fixing per node (already in the area files,
  checked against the Studio);
- model-changes: the changes the Studio adds (the chart data if not already MC-42; split harness).

**Open:** Q-H06 (the agent's proposals D-H37…D-H46 to confirm), Q-H07 (performance numbers), Q-H10 (part number per
configuration - one harness with every option's wires taped, or one part number per option set).

**Advice:** answer Q-H06 and Q-H10 first (a short session); Q-H07's numbers can stand as proposed.

## G3 - Layer 3, the areas, one at a time

**Holds:** the 13 area files in `3-areas/`: assignment, cabinets, cables, connectors, topology, routing, protection,
direct-entry, schematic-side, checks (HARN001…HARN012, PHYS001…PHYS013), harness-drawing, outputs, library.

**To update before the gate:** each area gets a short *In the Harness Studio* paragraph: where its functions sit on the
page and how many operations they take. Done: topology (TP-01a superseded, TP-02), connectors (CN-04a), protection (PR-01a),
assignment, cables, harness-drawing, outputs, schematic-side, checks (2026-12-25). Left: cabinets, routing, direct-entry,
library.

**Open:** Q-H08 (project defaults: end allowance 50 mm, length step 5 mm, bundle factor 1.25, draft segment 500 mm, spare
wire 300 mm), Q-H09 (smaller choices listed in each area).

**Advice:** review in the order of the plan, one or two areas per sitting; the mockup page of each area is the easiest way
to judge it.

## G4 - Delivery: plan and acceptance

**Holds:** [plan.md](plan.md) (the steps, re-cut 2026-12-25 for the Studio, owner: "như đề xuất của bạn") and
[acceptance.md](acceptance.md) (the owner's scenarios A-01…A-09: the trial drawing to shop prints; assignment and inline
connectors; a harness made directly; the shop builds from the prints; a change shows everywhere; a vehicle-sized project;
an add-on reads a harness; cabinet, bulkhead, cables; studs, rings, spare wires).

**To update before the gate:** acceptance scenarios written as Studio runs with their operation counts (A-02 Quick start
and by hand; A-05 the changes panel; A-08 the cable on the demo machine).

**Before code:** CLAUDE.md - harness code starts only after the owner signs off the Schematic step S9 (acceptance.md S9);
then after G4, with H0.

## Kept from the mockup work, for the gates

| Item | Where | For gate |
|---|---|---|
| Measures: 26 operations for the whole demo machine, 21 of them lengths; 6 operations for W2's parts | studio-proposal §5, §10 | G1 |
| D-H47…D-H50 approved 2026-12-24 | decisions.md | G1, G2 |
| Extension points `EXT` of the Studio page | studio-proposal §6, `studio.js` | G2 (HADR-0008) |
| Lessons from Capital, EPLAN Harness proD, Zuken E3.formboard, SKYCAD | studio-proposal §10 | G1, G3 |
| A part that fits no cavity is an error with its way out | connectors CN-04a, studio-parts.js | G3 |
| S3…S8 built and run: split / service break, length table and measured distances, cables, A3 sheet and overview, changes and releases, assign from the schematic | studio-proposal §11 | G1…G3 |
| Whole demo machine to production-ready: 15 operations, 2 tab switches, 0 dialogs | studio-proposal §11 | G1 (success measures) |
| New checks: pin with no cavity, parts that no longer fit, cable in two harnesses | studio-proposal §11, checks.md | G3 |
| *In the Harness Studio* paragraphs written: assignment, cables, harness-drawing, outputs, schematic-side, checks (with topology, connectors, protection before) | 3-areas | G3 |
| New feature proposals N1…N10 (reuse, tidy layout, clip rule, bend radius, strip and crimp data, cutting-machine export, compare with revision, variants, weight and cost, command box) | studio-proposal §11 | G1 (scope: after v1 unless the owner says) |
