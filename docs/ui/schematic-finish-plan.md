# Finishing the Schematic workspace (work plan)

Status: **Proposed** 2026-12-18 (asked for by the owner; nothing below starts before the order is agreed).
This file gives the order of what is left. What each piece does stays in its own CR or item file, linked per step.
"Finished" means the S9 gate of [PLAN.md §3 S](PLAN.md): the owner signs the Schematic workspace off and U4 (harness) may start.

## 1. What is left

| Group | Left | Where it is specified | Blocks the S9 scenario? |
|---|---|---|---|
| Library content | `library/` has 60 symbols and **no part**; 58 symbols to draw | P11, [symbol-groups.md §4](schematic/items/symbol-groups.md) | **yes**: a first start offers no part to assign |
| Finding | *Recent*, *Favourites*, *In this project* in the Insert dialog | CR-40 slice d | no |
| Supply rails | KL.30 / 15 / 31 as a named potential | [symbol-groups.md §5](schematic/items/symbol-groups.md); needs its own CR | no, but every vehicle drawing uses them |
| Plot frames | title block gallery, Placeholder tool, library updates, the page's new layout | CR-36 slices d…g | no; *Title block*, *Placeholder*, *Show expressions* are greyed on the ribbon until then |
| Logo | Image on a page and in a title block | CR-35 step 3, CORE-B6, SR-INS-15 (deferred by the owner) | no |
| Ribbon items that run nothing | SR-INS-15 *Image*; SR-PAGE-13 *Device list page*; SR-LIB-10 and SR-DEV-17 *Promote to library*; SR-WT-10 *Assign to harness* (stays off until U4.2) | [schematic.md §4](schematic/schematic.md) | no |
| Acceptance | gates S7, S8, P and S9 open; the U2 and U3 rows mostly unchecked; the S9 script is older than CR-37 and ADR 0023 (it uses Quick insert and a part editor with its own symbol) | [acceptance.md](acceptance.md) | **yes** |

## 2. Order

Each step ends with related tests green, a review, a commit and a note in PLAN.md §4; the full suite runs at the end of every step.

### F1 - Insert finds what was used (CR-40 d). Small
*Recent*, *Favourites* and *In this project* above the tree, on both tabs. The first two are one list with the Library page:
`RecentlyUsed` and `Favourites` are the Library module's today, so they move to the Sdk (modules never reference each other).
**Done when** a symbol placed from Insert is under *Recent* on the Library page, and the reverse; a favourite survives a restart.

### F2 - First 27 symbols (CR-40 e). Medium
Drawn to [16-drawing-standard.md](../16-drawing-standard.md), with function types, English and Vietnamese names and keywords;
"(ADR 0021 …)" leaves the old descriptions.
**Done when** the owner has looked at one sheet of all 27 and said which to redraw.

### F3 - Gate of step P, then the first parts (P11). Large; needs the owner
1. The owner runs row P of acceptance.md. P11 comes after it because a change of the part model would mean doing the parts again.
2. Parts in batches by product group, a sheet per batch to review: (a) fuses, breaker, fusible link; (b) relays;
   (c) battery, alternator, starter, battery switch; (d) switches, emergency stop; (e) lamps, horn, beacon, valve, sensor;
   (f) ECU; (g) housings and FLRY wires.

The 48 parts in `tests/TestLibrary` are in the new format already and serve as the starting point, not as the answer: each is
checked against a datasheet (pins, functions, values) before it enters `library/`. A part nobody can check stays out.
**Done when** `samples/machine-24v.dcad` and `samples/headlamp.dcad` can be drawn from the bundled library alone.

### F4 - Supply rails. Medium; needs a CR first
EPLAN has a *potential*: a name with a type (supply, ground) that the net carries, drawn by a connection symbol. Today dcad can
name a wire's signal (CR-32), but that only names the net: two wires named `30` on two pages are not joined by it, so the user
draws a wire with off-page arrows between them. The CR proposes one rail symbol with a name, and says when equal names join
nets. This changes connectivity (Core and Engine, test-first), so it comes before the sign-off and not after it.
**Done when** KL.30 on page 1 feeds a fuse on page 3 with no off-page arrow, and DRC reports two supplies on one net.

### F5 - Plot frames finished (CR-36 d…g) and the logo (CR-35 step 3). Large
Order: d (title block gallery) → Image (project assets, CORE-B6) → e (Placeholder) → f (updates) → g (page layout). Image comes
early because the gallery, the page and SR-INS-15 all use it. It needs two answers from the owner: SVG allowed or only PNG / JPG,
and the largest file size.
**Done when** a company frame with a logo is made, used by a new project, changed in the library and updated in the project.

### F6 - Small open ends. Small
- SR-LIB-10 and SR-DEV-17: bind *Promote to library* to the action the Library page has.
- SR-PAGE-13: a *Device list* page, generated like the Contents page (CR-35 step 8), never stored.
- Pasting into another project a device whose part is only in the first project (SE-10): check today's behaviour; carry the part along.
- Performance on a vehicle-sized project (D8, D9, V4 in [open-questions.md](../open-questions.md)): measure open, pan, one edit and a
  10 000-row table; change code only where a budget is missed.

### F7 - Sign-off (S9). Needs the owner
1. The S9 script is rewritten for today's app: Insert instead of Quick insert, devices with no part, the symbol editor apart
   from the part editor, rails and the logo included. `S9ScenarioTests` follows it.
2. The agent runs it with the app started on empty settings, in Vietnamese and in English, and fixes what it finds.
3. The owner runs it once. The open rows of S7 and S8 are checked in the same run; U2 and U3 rows it covers are closed with it.
4. After the sign-off: U4 (harness).

### Beside the steps
The other 31 symbols (CR-40 f) and more parts are content with no dependency. They fit between steps and do not hold the sign-off.

## 3. Left out on purpose

| Idea | Why not now |
|---|---|
| Macros (a saved piece of circuit) | the most useful next feature, EPLAN's *window macro*; needs a CR; copy and paste covers the need until then. First after the sign-off |
| Release and revisions (M6-T6) | needed before drawings go to a workshop officially; its own milestone item |
| Excel import (M6-T3, T8) | export is built; import touches nothing above |
| High voltage | symbols and product groups of their own; its own CR |
| Part lifecycle and families (CR-13) | deferred by the owner |
| Parallel wires (WR-22), obstacle avoidance (WR-05), minimap, thumbnails, sub-pages, measuring, key rebinding | deferred in PLAN.md |

## 4. Risks

| Risk | What is done about it |
|---|---|
| The gate of P finds a model change after parts are made | the gate comes first in F3 |
| Rails change how nets are built | CR and tests first; nets of both samples compared before and after |
| Part data is wrong | datasheet per part, named in the part; unchecked parts stay out |
| Gates pile up and are run all at once | F3 takes one gate early; F7 joins the others in one script |
