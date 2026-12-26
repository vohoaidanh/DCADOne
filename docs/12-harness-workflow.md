# 12 — Harness Workflow (user scenario)

> **Replaced by [docs/harness/1-overview/workflow.md](harness/1-overview/workflow.md) (2026-12-26, D-H03, D-H100).** Kept as a source; nothing here is to be built.

Example: headlamp circuit already drawn. Engine bay: battery G1, fuse box A20, relay K3,
lamps E1/E2, ground GP101. Dash: switch S1. Target harnesses **W1** (engine bay) and **W2** (dash).

## Step 0 — Precondition
Every device has a **Location** chosen from the project's location list (`engine_bay`, `dash`,
`front_L`, …). Locations are the key for automatic harness assignment.

## Step 1 — Create harnesses
- **Harness Wizard** (`Harness ▸ Harness Wizard`): reads locations, proposes "W1 for engine_bay,
  front_L, front_R; W2 for dash", creates harnesses + location rules in one transaction.
- Manual: `HN` (New Harness) → tag, name, part number.

## Step 2 — Assign connectors to harnesses
**Harness Assignment** grid, one row per harness connector:

| Connector | Device | Location | Harness | Source |
|---|---|---|---|---|
| K3.P | Headlamp relay | engine_bay | W1 | rule |
| S1.X1 | Light switch | dash | W2 | rule |
| E1.X1 | Left headlamp | front_L | — ⚠ | unassigned |

- Edit cells, or add rules (`front_L → W1`).
- On the schematic: select devices → context menu **Assign to harness ▸ W1**.
- **View ▸ Color by harness**: wires drawn in their harness color, unassigned wires red,
  cross-harness wires dashed.

## Step 3 — Resolve cross-harness wires
DRC `HARN002` lists them. **Fix…** opens a wizard:
1. Pick existing inline connector (X100) or create one (choose male/female housing pair).
2. dcad proposes free pins; default groups **all W1↔W2 wires into the same inline connector**.
3. Preview: `1023` → `1023a` (W1) + `1023b` (W2).
4. Choose whether X100 is shown on the schematic.
Apply = one undoable transaction.

## Step 4 — Housings, terminals, seals
**Connector Table** tab per harness: one block per connector, one row per cavity
(cavity, wire, CSA, color, terminal, seal, far end).
- Housing defaults from the device port's mating part.
- Terminal suggested from wire CSA + compatibility; **Auto-fill** sets every cavity with exactly one valid option.
- Missing data highlighted.

## Step 5 — Topology
Harness document **W1 – Topology** (own canvas) with an **Unplaced connectors** panel.

- **A. Draft generation:** `Generate draft topology` creates a trunk with one branch per connector
  (default lengths). User reshapes and edits lengths.
- **B. Manual drawing (polyline-like):**
  1. `SG` (Segment): click start, click next → command line asks `Length <mm>:` → type `800`.
  2. Click on an existing segment to split it and create a branch node.
  3. Drag connectors from Unplaced connectors onto node ends (they snap to the node).
  4. `SP` on a segment places a splice node; `CL` places a clip/fixing node.

**Real length is independent of drawn length.** Formboards are often not to scale; each segment
stores `LengthMm`, the drawing may differ. **Scale to length** re-positions nodes so drawing = 1:1.

Live feedback: wire count and estimated bundle diameter per segment (`Ø 9.4 · 14 wires`);
selecting a wire highlights its route; **cross-probing** — selecting a wire/connector in the
topology highlights it on the schematic and vice versa.

## Step 6 — Routing
Automatic shortest path. Force: select wire → **Route via** → pick segments.
Wires without a path appear as `Unrouted` in DRC.

## Step 7 — Protections and fixings
Select segment(s) → **Add protection** (tape, conduit, sleeve; size suggested from bundle
diameter; optional start/end offsets). Fixing nodes carry a part (clip, grommet).

## Step 8 — Check
Harness DRC (`HARN*`, `PHYS*`). Clicking an issue zooms to it in schematic or topology.

## Step 9 — Formboard drawing
**Create formboard drawing** generates a drawing sheet: topology with dimensions, connector
charts, BOM, notes, revision table, title block. Tables can be moved; content stays linked to the
model. Details: [13-shop-documents.md](13-shop-documents.md).

## Step 10 — Output and release
Export PDF, Excel, cut list CSV, test table. **Release** records a revision and locks wire numbers.

## Change scenarios

| Change | Behaviour |
|---|---|
| New wire on schematic | Auto-assigned by rules, auto-routed; `Unrouted` if a connector is not on the topology |
| Device location changed | Its connectors change harness; new cross-harness wires flagged with a Fix |
| Split W1 into W1a/W1b | Select connectors/region in topology → **Split harness** → proposes inline connector placement |
| Merge harnesses | **Merge harness** removes the inline connector, re-joins wires |
| Segment length changed | Wire lengths, BOM, cut list update immediately |
| Released harness edited | Warning banner; changes recorded for the next revision |
