# Harness design (dcad)

The one place for the harness part of dcad: its requirements, design, decisions, plan and acceptance. It is written
on its own, from the general to the detail; older documents are read once, discussed with the owner, and what is kept
is written here (changed where needed). Elsewhere a document is only referred to, never copied.

Reading order: this file, then the layer being worked on. A session needs this file and the file it works on, no more.

## Structure

| Layer | File | What it says | Status |
|---|---|---|---|
| 1 Overview | `1-overview/vision-scope.md` | The problem, the users, what v1 does and leaves out, how success is judged | **approved** G1 2026-12-25 (D-H51, D-H63) |
| | `1-overview/workflow.md` | The work from start to end, and what a change does | **approved** G1 2026-12-25 (D-H51, D-H63) |
| | `1-overview/requirements.md` | Requirements `HR-xx`, each with a priority and how it is checked; a table to the area items and tests | **approved** G1 2026-12-25 (D-H51, D-H63) |
| 2 Design | `2-design/domain-model.md` | Concepts and stored data, invariants | **approved** G2 2026-12-25 (D-H68) |
| | `2-design/derived-data.md` | What is computed: a wire's harness, runs, real ends, paths, lengths, bundles | **approved** G2 2026-12-25 (D-H68) |
| | `2-design/file-format.md` | What the project files gain | **approved** G2 2026-12-25 (D-H68) |
| | `2-design/architecture.md` | Projects and modules, meeting the schematic, add-ons, caching, performance, tests | **approved** G2 2026-12-25 (D-H68) |
| | `2-design/model-changes.md` | Every change to today's code, `MC-nn`, for the plan | **approved** G2 2026-12-25 (D-H68) |
| | `2-design/glossary.md` | Terms, English and Vietnamese | written |
| 3 Areas | `3-areas/<area>.md` | One area each (see below) | **approved** G3 2026-12-25 (D-H78); direct-entry is out of v1 (D-H70) |
| | `ui/` | The mockup: `ui/studio.html`, the **Harness Studio** (S1…S20), with its notes `ui/studio-proposal.md`; `ui/m1-assignment.html` is the earlier one | looked at with the owner through 2026-12-25 |
| Delivery | `plan.md` | Steps H0…H9 and when each is done (re-cut 2026-12-25 for the Studio) | **approved** G4 2026-12-25 (D-H78) |
| Gates | `gates-draft.md` | G1…G4 prepared for the owner: what each holds, what to update, what is open | kept up to date by the agent |
| | `acceptance.md` | The owner's acceptance scenarios A-01…A-10 | **approved** G4 2026-12-25 (D-H78) |
| Decisions | `adr/` | Architecture decisions of the harness, `HADR-nnnn` | HADR-0001…0008 accepted at G2 (D-H68) |
| | `decisions.md` | Smaller decisions `D-Hnn` and change requests `CR-Hnn` | started |
| | `open-questions.md` | Open questions, each saying which file it holds up | started |

Areas (layer 3, D-H28), one file each, written in this order once layer 2 is approved: assignment, cabinets, cables,
connectors, topology, routing, protection, direct-entry, schematic-side, checks, harness-drawing, outputs, library.

## Gates

| Gate | Written | The owner approves |
|---|---|---|
| G1 | Layer 1 | the problem and the scope |
| G2 | Layer 2 (and any HADR it needs) | the frame everything stands on |
| G3 | Layer 3, one area at a time | each area |
| G4 | `plan.md`, `acceptance.md` | the order of the work |

Code starts after G4, with H0.

## Conventions

- English; discussions with the owner are in Vietnamese. A file stays under about 300 lines; a longer one is split.
- Ids: requirements `HR-01`; area items by area (`TP-01` topology, `CN-01` connectors, …); decisions `D-H01`, change requests
  `CR-H01`, architecture decisions `HADR-0001`.
- Every area file has the same headings: Purpose · Requirements met · How EPLAN Harness / Capital do it, and what dcad
  chooses · Behaviour (numbered items, each with a concrete case) · Screens · Data and commands · Tests (Given / When / Then)
  · Open questions.
- Decisions of the whole project (ADRs in `docs/adr/`, `docs/11-agent-guide.md`) still hold; a harness document refers to
  them by link. A harness decision that would change one of them is a HADR that says so.
- Reference apps: EPLAN Harness proD and Siemens Capital Harness, adapted to dcad's rules.

## Sources read once, then replaced here

`docs/01-product-vision.md` (harness parts), `docs/04-domain-model.md` (harness parts), `docs/06-harness-engine.md`,
`docs/12-harness-workflow.md`, `docs/13-shop-documents.md`, `docs/ui/harness/` (workspace spec and mockups), the U4 rows
of `docs/ui/PLAN.md`, harness items of `docs/ui/core-changes.md`. When the matching file here is approved, the source gets
a line at its top: "Superseded by docs/harness/…".
