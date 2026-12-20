# Finishing the Schematic workspace (work plan)

Status: **Approved** 2026-12-18 (owner: the order F1 → F7, without the supply rails and without the logo).
This file gives the order of what is left. What each piece does stays in its own CR or item file, linked per step.
"Finished" means the S9 gate of [PLAN.md §3 S](PLAN.md): the owner signs the Schematic workspace off and U4 (harness) may start.

## 1. What is left

| Group | Left | Where it is specified | Blocks the S9 scenario? |
|---|---|---|---|
| Library content | `library/` has 60 symbols and **no part**; 58 symbols to draw | P11, [symbol-groups.md §4](schematic/items/symbol-groups.md) | **yes**: a first start offers no part to assign |
| Finding | *Recent*, *Favourites*, *In this project* in the Insert dialog | CR-40 slice d | no |
| Plot frames | nothing (F5 built 2026-12-19) | CR-36 | no |
| Ribbon items that run nothing | SR-INS-15 *Image* (stays off, the logo is left out); SR-WT-10 *Assign to harness* (stays off until U4.2) | [schematic.md §4](schematic/schematic.md) | no |
| Acceptance | gates S7, S8, P and S9 open; the U2 and U3 rows mostly unchecked; the S9 script is older than CR-37 and ADR 0023 (it uses Quick insert and a part editor with its own symbol) | [acceptance.md](acceptance.md) | **yes** |

## 2. Order

Each step ends with related tests green, a review, a commit and a note in PLAN.md §4; the full suite runs at the end of every step.

### F1 - Insert finds what was used (CR-40 d). Small. **Built 2026-12-18**
*Recent*, *Favourites* and *In this project* above the tree, on both tabs. The first two are one list with the Library page:
`RecentlyUsed` and `Favourites` are the Library module's today, so they move to the Sdk (modules never reference each other).
**Done when** a symbol placed from Insert is under *Recent* on the Library page, and the reverse; a favourite survives a restart.

### F2 - First 27 symbols (CR-40 e). Medium. **Built 2026-12-18**, waits for the owner's look
Drawn to [16-drawing-standard.md](../16-drawing-standard.md), with function types, English and Vietnamese names and keywords;
"(ADR 0021 …)" leaves the old descriptions.
**Done when** the owner has looked at one sheet of all 27 and said which to redraw.

### F3 - Gate of step P, then the first parts (P11). Large; needs the owner
1. The owner runs row P of acceptance.md. P11 comes after it because a change of the part model would mean doing the parts again.
2. Parts in batches by product group, a sheet per batch to review: (a) fuses, breaker, fusible link; (b) relays;
   (c) battery, alternator, starter, battery switch; (d) switches, emergency stop; (e) lamps, horn, beacon, valve, sensor;
   (f) ECU; (g) housings and FLRY wires.

Batch (a) **built 2026-12-19**, before the gate (owner: go on): 61 parts - ATO, MINI, MICRO2, MAXI, MIDI and MEGA fuses and an
ATO-footprint breaker; what each was checked against is in [library/README.md](../../library/README.md). No fusible link part.
The gate of P passed 2026-12-19 (owner). **Batches (b)…(g) built 2026-12-19, a first selection** (owner: real makers of off-highway and
autonomous machines, a few parts per kind): 36 parts of 14 makers and 15 FLRY-B wires, each with its datasheet in
[library/README.md](../../library/README.md). Still without a part, for want of a readable datasheet: alternator, starter, ignition
switch, safety relay, fusible link, radar, 3D camera, wireless emergency stop. A four-pair Ethernet port has no block yet (LiDAR).

The 48 parts in `tests/TestLibrary` are in the new format already and serve as the starting point, not as the answer: each is
checked against a datasheet (pins, functions, values) before it enters `library/`. A part nobody can check stays out.
**Done when** `samples/machine-24v.dcad` and `samples/headlamp.dcad` can be drawn from the bundled library alone.

### F4 - Supply rails. Left out by the owner, 2026-12-18 (see §3)

### F5 - Plot frames finished (CR-36 d…g). Large. **Built 2026-12-19**, waits for the owner's look
Order: d (title block gallery) → e (Placeholder) → f (updates) → g (page layout).
**Done when** a company frame is made, used by a new project, changed in the library and updated in the project
(`ShellScreenshotTests.ACompanyFrame_IsMade_Used_ChangedInTheLibrary_AndUpdatedInTheProject` does it in the whole shell, with a library on disk).

### F6 - Small open ends. Small. **Built 2026-12-19**
- SR-LIB-10 and SR-DEV-17: *Promote to library* (`PROMOTE [<id>]`) lists the parts and symbols made in the project, those of the selected
  devices checked when there are any; the Library page's action saves through the same `Upkeep.Promotion`.
- SR-PAGE-13: a *Device list* page (`NEWDEVICELIST`, `SheetKind.DeviceList`), drawn by `GeneratedPages` from the report the Devices
  table exports, never stored. The page file's `kind` and `harness` were missing from the published schema; they are in it now.
- Pasting into another project a device whose part is only in the first project (SE-10): **built 2026-12-19**, with shapes and wire groups.
- Performance on a vehicle-sized project (D8, D9, V4 in [open-questions.md](../open-questions.md)): measure open, pan, one edit and a
  10 000-row table; change code only where a budget is missed. Measured by `VehicleSizedProjectTests`; the numbers are in
  open-questions.md (D8, D9, V4). Only the Devices table was changed (it looked for every row in every other one on each edit).

### Added 2026-12-19 ([decisions.md](decisions.md))
- CR-47 *Automatic wires keep apart*: approved and **built 2026-12-19**. It changes how every drawing looks, so it comes before the
  owner's last run.
- CR-48 *Revisions are made in dcad*: approved and **built 2026-12-19**.
- CR-49 *Ready for a second workspace and for plugins*: Proposed; after F7, before U4.
- CR-50 *A controller drawn as boxes of chosen channels*: approved and **built 2026-12-19**, before the owner's run of S9.
- CR-51 *The channels of a controller say what they are*: approved and **built 2026-12-20**.

### F7 - Sign-off (S9). Needs the owner
1. The S9 script is rewritten for today's app: Insert instead of Quick insert, devices with no part, the symbol editor apart
   from the part editor. `S9ScenarioTests` follows it. **Done 2026-12-19.**
2. The agent runs it with the app started on empty settings, in Vietnamese and in English, and fixes what it finds. **Done 2026-12-19**
   ([decisions.md](decisions.md), "F7, the agent's run").
3. The owner runs it once. The open rows of S7 and S8 are checked in the same run; U2 and U3 rows it covers are closed with it.
4. After the sign-off: U4 (harness).

### Beside the steps
The other 31 symbols (CR-40 f) and more parts are content with no dependency. They fit between steps and do not hold the sign-off.

## 3. Left out on purpose

| Idea | Why not now |
|---|---|
| Supply rails (KL.30 / 15 / 31 as a potential that joins nets by name) | left out by the owner, 2026-12-18; a supply on another page is still drawn with off-page arrows |
| Logo / images (CR-35 step 3, CORE-B6, SR-INS-15) | left out by the owner, 2026-12-18 |
| Macros (a saved piece of circuit) | the most useful next feature, EPLAN's *window macro*; needs a CR; copy and paste covers the need until then. First after the sign-off |
| Releasing a harness (the rest of M6-T6) | revisions of the project are built (CR-48); a harness has none before U4 |
| A read-only copy of the project and a PDF kept at each release; then comparing with it (EPLAN: reference project, property comparison) | put off by the owner, 2026-12-19; adds to CR-48 and changes nothing built. Needs a CR; the copy comes before the comparison |
| Excel import (M6-T3, T8) | export is built; import touches nothing above |
| High voltage | symbols and product groups of their own; its own CR |
| Part lifecycle and families (CR-13) | deferred by the owner |
| Parallel wires (WR-22), obstacle avoidance (WR-05), minimap, thumbnails, sub-pages, measuring, key rebinding | deferred in PLAN.md |

## 4. Risks

| Risk | What is done about it |
|---|---|
| The gate of P finds a model change after parts are made | the gate comes first in F3 |
| Part data is wrong | datasheet per part, named in the part; unchecked parts stay out |
| Gates pile up and are run all at once | F3 takes one gate early; F7 joins the others in one script |
