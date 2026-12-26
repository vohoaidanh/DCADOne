# Harness (dcad)

The one place for the harness part of dcad: what it must do, how it is made, in which steps, and where we are.

**Where we are: [STATUS.md](STATUS.md). What to do next: the sheet of the next step in `steps/`.**

## Which file for what

| You want to | Open |
|---|---|
| know where we are | [STATUS.md](STATUS.md) (made from the sheets) |
| build or try a step | its sheet, `steps/<step>.md`: what comes out, changes, tests, tasks, what the owner tries |
| see the order and the rules of a step | [plan.md](plan.md) |
| know what must be possible, and in which step | [1-overview/requirements.md](1-overview/requirements.md) (`HR-nn`) |
| know what is in v1 and why | [1-overview/vision-scope.md](1-overview/vision-scope.md), [workflow.md](1-overview/workflow.md) |
| look up what is stored, computed, saved | [2-design/domain-model.md](2-design/domain-model.md), [derived-data.md](2-design/derived-data.md), [file-format.md](2-design/file-format.md) |
| see where the code goes | [2-design/architecture.md](2-design/architecture.md); each change and its step: [model-changes.md](2-design/model-changes.md) (`MC-nn`) |
| know how one thing behaves, with cases | `3-areas/`: `AS` assignment, `CB` cabinets, `CA` cables, `CN` connectors, `TP` topology, `RT` routing, `PR` protection, `SS` schematic-side, `CK` checks, `HD` harness-drawing, `OU` outputs, `LB` library (`DE` direct-entry is after v1) |
| know every function and its place in the menus | [features.md](features.md) (`F-nn`) |
| try the whole | [acceptance.md](acceptance.md) (`A-nn`) |
| know why | [decisions.md](decisions.md) (`D-Hnn`), `adr/` (`HADR-nnnn`), [open-questions.md](open-questions.md) |
| see it | `ui/studio.html`, the mockup, S1…S26; `?machine=telehandler` opens the real one; notes in `ui/studio-proposal.md` |
| see what a machine as it is built asks for | [reference-machine.md](reference-machine.md) |

## How they hang together

```
requirement HR ──► step sheet ◄── change MC        the sheet is what one works with;
      │               │  ▲                          layers 1 to 3 are looked up from it
      ▼               ▼  │
  area item       test [Trait("Harness", "HR-60")]
                      │
                      ▼
                 STATUS.md ──► the owner tries ──► Accepted
```

Two checks hold it, run before each commit of these files:

- `node docs/harness/check-docs.mjs`: every requirement of v1, change, item and function has its step; the order holds; every name and link exists; a built
  step has a test for each of its requirements. `--write` makes STATUS.md.
- `node docs/harness/ui/check-features.mjs`: no function of the Studio is lost, unnamed or in two places.

## Rules of these documents

- English; talks with the owner in Vietnamese. A file stays under about 300 lines.
- **Each fact in one file.** A sheet points to an item or a rule, it does not tell it again. What a decision changes is changed in every file it touches,
  the same day.
- Ids never change and are never used again.
- Layers 1 and 2 (approved at G1 and G2, D-H63, D-H68), 3 (G3) and the plan (G4, D-H78), changed after the review of 2026-12-26 (D-H87…D-H101, waits for the owner's G5), change only through a row in `decisions.md` with the owner's words.
- An area file has: Purpose · Requirements met · How EPLAN Harness / Capital do it, and what dcad chooses · Behaviour (numbered items, each with a case) ·
  Screens · Data and commands · Tests (Given / When / Then) · Open questions.
- Decisions of the whole project (`docs/adr/`, `docs/11-agent-guide.md`) hold; a harness decision that would change one of them is a HADR that says so.
- Reference apps: EPLAN Harness proD and Siemens Capital Harness, adapted to dcad's rules.
- Older harness documents (`docs/06-harness-engine.md`, `docs/12-harness-workflow.md`, `docs/13-shop-documents.md`, `docs/ui/harness/`, the harness parts of
  `docs/01` and `docs/04`, the U4 rows of `docs/ui/PLAN.md`) are replaced by this folder.
