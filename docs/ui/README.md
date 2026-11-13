# dcad UI specification

This folder is the **single source of truth for the dcad user interface**: the workbench shell, the
Schematic workspace and the Harness workspace (the Layout / panel workspace will be added here when it is
designed). It replaces `docs/m5b-schematic-ui/` and the UI parts of `docs/07-ui-ux.md`.

Written for coding agents and contributors. Read §1–§4 before touching any UI code.

## 1. How the specification is organised

| What | Where | Role |
|---|---|---|
| How the screen looks | `*.html` mockups | **Canonical for arrangement, sizes, order of controls, labels, icons and visual states.** Open them in a browser; they are interactive (switch ribbon tabs, selection, tools, documents). |
| How it behaves | `*.md` files | **Canonical for behaviour, data, commands, tests and acceptance.** Every control in an HTML mockup has an ID that is described in an MD file. |
| In which order it is built | [PLAN.md](PLAN.md) | **The only build order.** Steps U0…U5, each with a gate. |
| What was decided | [decisions.md](decisions.md) | Frozen decisions and the change-request log. |
| Which model changes are needed | [core-changes.md](core-changes.md) | Every change to `Dcad.Core` / file format required by the UI, with its ADR and plan step. |
| How a device is drawn in each kind of drawing | [representations.md](representations.md) | View kinds, symbol library, artwork, display rules, module contracts. |
| How the owner accepts work | [acceptance.md](acceptance.md) | Run sheet per plan step. |

File map:

```
docs/ui/
├─ README.md            this file
├─ PLAN.md              build order with gates (U0 … U5)
├─ decisions.md         frozen decisions, open questions, change requests
├─ core-changes.md      model / format / command changes (CORE-A1 … CORE-E2, CMD-*)
├─ representations.md   view kinds, symbol library, artwork, label templates, module contracts
├─ acceptance.md        owner run sheet per step
├─ assets/              spec.css, spec.js — shared code of the HTML mockups (not app code)
├─ shell/               shell.html + shell.md          (SH-*)   workbench common to all workspaces
├─ schematic/           schematic.html + schematic.md  (SR-*, SC-*) + items/ (PR, PG, TB, CV, SE, SY, WR, TX, XR, DL, ST, VS; SF, MD, LB, PE, SD, DP, RP)
└─ harness/             harness.html + formboard.html + harness.md (HR-*, HC-*, FB-*)
```

## 2. Rules for agents

1. **Work only on the current plan step.** [PLAN.md](PLAN.md) says which step is current. Do not implement
   an item that belongs to a later step, even if it looks easy, and do not "improve" an item of an earlier
   step that is already **Done**.
2. **Implement only items with status `Ready`.** `Draft` items may still change; ask the owner (or propose a
   change request) instead of guessing.
3. **A step is a vertical slice.** It delivers everything its items need: model access, commands, ribbon
   buttons, context-menu entries, Properties fields, shortcuts, settings, localisation (en + vi), tests and
   the acceptance check. Nothing of a finished step is left for "later polishing".
4. **HTML and MD must agree.** If you find a difference, the MD wins for behaviour and the HTML wins for
   layout; record the difference as a change request in [decisions.md](decisions.md) and stop.
5. **Frozen means frozen.** After the owner accepts a step, its items become `Done` and its decisions
   `Frozen`. Changing them needs a change request (CR) in [decisions.md](decisions.md) with the list of
   affected items, tests and steps, approved by the owner, before any code is touched.
6. **Precedence when documents differ:** [decisions.md](decisions.md) › [core-changes.md](core-changes.md) ›
   `shell.md` / `schematic.md` / `harness.md` › `schematic/items/*.md` › older docs (`07-ui-ux.md`,
   `docs/proposals/`). Known conflicts are already resolved in [decisions.md §3](decisions.md#3-resolved-conflicts-between-documents).
7. The general project rules still apply: [11-agent-guide.md](../11-agent-guide.md) (layers, commands, tests,
   zero warnings, `dotnet format`, DCO sign-off, English in the repo, UI strings in `.resx` en + vi).

## 3. Item statuses

| Status | Meaning | Who changes it |
|---|---|---|
| `Draft` | Written, not yet frozen; may change | owner / spec author |
| `Ready` | Frozen for implementation in its plan step | owner, at the gate before the step (U0.3, U2.0, …) |
| `In progress` | Being implemented in the current step | agent |
| `Done` | Implemented, tests green, accepted by the owner | owner, at the step gate |
| `Deferred` | Moved out of v1 or to a named later step | owner, via decisions.md |

The status of every item lives in one place: the item table of its step in [PLAN.md](PLAN.md).

**Definition of Ready.** An item may be set to `Ready` only when:

1. its HTML mockup state and its MD description exist and agree (layout and behaviour); for the items of the S
   steps the wireframe and size table in the item file take the place of the HTML mockup (D-44);
2. every control it adds has an ID, `en` + `vi` label, shortcut (or none), and exactly one plan step;
3. an interactive tool or multi-step command has a **state transition table**, a rejection behaviour and
   Given / When / Then acceptance ([doc-conventions.md](../doc-conventions.md) §4.1);
4. every document change it causes names its command (existing or `CMD-*`) with pre/postconditions
   ([doc-conventions.md](../doc-conventions.md) §4.2) and the number of undo steps (normally one);
5. no value is left for the implementer to choose — defaults, units, limits and message texts are written,
   or listed as an open question with a proposal ([doc-conventions.md](../doc-conventions.md) §3);
6. its row in [acceptance.md](acceptance.md) exists.

## 4. Language

English for all text in this folder (ADR 0009). Every user-visible label in the catalogues has an `en` and a
`vi` column; these become the `.resx` entries (`Strings.resx`, `Strings.vi.resx`). Terms follow
[glossary.md](../glossary.md).

## 5. ID scheme and old IDs

| Prefix | Area | File |
|---|---|---|
| `SH-nn` | Shell (title bar, ribbon host, left column, status bar, command input…) | [shell/shell.md](shell/shell.md) |
| `SR-<TAB>-nn` | Schematic ribbon button / command | [schematic/schematic.md](schematic/schematic.md) |
| `SC-<AREA>-nn` | Schematic left column, Properties, tool options, context menus, status fields | [schematic/schematic.md](schematic/schematic.md) |
| `PR PG TB CV SE SY WR TX XR DL ST VS` | Schematic behaviour items | [schematic/items/](schematic/items/) |
| `SF MD LB PE SD DP RP` | Schematic solidification (steps S2b…S8): symbol-first, devices drawn in pieces (`device-functions.md`), libraries, part editor, symbol editor, productivity, outputs | [schematic/items/](schematic/items/) |
| `HR-<TAB>-nn` | Harness ribbon button / command | [harness/harness.md](harness/harness.md) |
| `HC-<AREA>-nn` | Harness documents, left column, Properties, behaviours | [harness/harness.md](harness/harness.md) |
| `FB-nn` | Formboard drawing, connector tables, artwork, display profiles | [harness/harness.md](harness/harness.md) |
| `REP-nn` | Representations, symbol library, module contracts | [representations.md](representations.md) |
| `CORE-xn`, `CMD-xxx` | Model / format change, new core command | [core-changes.md](core-changes.md) |
| `D-nn`, `CR-nn` | Decision, change request | [decisions.md](decisions.md) |
| `Ux.y`, `Sn` | Plan step | [PLAN.md](PLAN.md) |

Old IDs from `docs/m5b-schematic-ui/` that were replaced (item files in `schematic/items/` still mention
some of them):

| Old | New | Old | New |
|---|---|---|---|
| LY-01 regions | SH-01 | WS-01 menu bar | SH-05 + ribbon catalogues (no menus) |
| LY-02 title row | SH-02 | WS-02 toolbars | SH-05, SH-11 |
| LY-03 menu contents | SR-*, HR-* | WS-03 icon set | SH-22 |
| LY-04 command bar | SH-05 | WS-04 status bar | SH-13 |
| LY-05 tool strip | SH-11 | WS-05 document tabs | SH-10 |
| LY-06 left sidebar | SH-08, SC-NAV-* | WS-06 layout persistence | SH-18 |
| LY-07 properties | SH-09, SC-PROP-* | WS-07 context menus | SH-28, SC-CTX-* |
| LY-08 collapse / focus | SH-08, SH-18 | WS-08 tooltips | SH-05 |
| LY-09 command input | SH-14 | WS-09 welcome page | SH-19 |
| LY-10 bottom drawer | SH-12 | WS-10 title / dirty marker | SH-02 |
| LY-11 status bar | SH-13 | WS-11 full screen / focus | SH-18 |
| LY-12 palette | SH-15 | WS-12 multiple windows | SH-30 |
| LY-13 tabs | SH-10 | WS-13 keyboard focus | SH-17 |
| LY-14 visual language | SH-22 | WS-14 high DPI | SH-23 |
| LY-15 toasts | SH-16 | PN-01, PN-02..PN-06 navigators | SC-NAV-* |
| LY-16 first-run layout | SH-18 | PN-07, PN-08 part library | SC-NAV-03 |
| CMD-01 command list | SR-*, SH-25 | PN-09..PN-11 properties | SH-09, SC-PROP-* |
| CMD-02 coordinate input | SH-14 | PN-12 messages panel | SH-12 |
| CMD-03 autocomplete | SH-14 | PN-13 DRC markers | SR-CHECK-03 |
| CMD-04 repeat | SH-14 | PN-14 undo history | SH-29 |
| CMD-05 keyboard map | SH-17 | PN-15 default layout | SH-01 |
| CMD-06 shortcuts window | SH-17 | PN-16 panel shortcuts | SH-17 |
| CMD-07 rebinding | SH-17 (Deferred) | CMD-08 prompt near cursor | SH-14 |
| CMD-09 localized prompts | SH-14 | CMD-10 feedback | SH-16 |

## 6. Viewing the mockups

Open the HTML files directly (double-click, or `start docs/ui/shell/shell.html`). They load
`assets/spec.css` and `assets/spec.js` by relative path, plus fonts and icons from Google Fonts (without
internet the icons show as words; layout is unaffected). The mockups are **specification only**: no code,
icons or artwork from them is copied into the app; the app uses the icon set chosen in SH-22.
