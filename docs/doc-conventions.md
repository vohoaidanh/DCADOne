# Documentation conventions

Written for coding agents and contributors who read or change anything under `docs/`. It says which
document is authoritative for what, how documents change, and what a specification must contain before
anyone implements it. The goal is that nobody has to invent behaviour, numbers or rules while coding.

## 1. Document classes

Every file under `docs/` belongs to exactly one class. The class of each file is listed in
[README.md](README.md).

| Class | Binding? | Examples | Changes through |
|---|---|---|---|
| **Decision** | Yes, highest | `adr/*.md`, `ui/decisions.md` | A new ADR (never edit an accepted ADR's decision) / a CR in `ui/decisions.md` |
| **Specification** | Yes | `03`, `04`, `05`, `06`, `13`, `14`, `15`, `ui/**` | Edit in the same commit as the code that changes the behaviour |
| **Plan** | Yes, for order and scope | `10-implementation-plan.md`, `ui/PLAN.md` | Owner approval; agents only mark tasks done |
| **Rules** | Yes | `11-agent-guide.md`, this file, `08-tech-stack.md` (licence allowlist) | Owner approval |
| **Tracking** | Yes, until closed | `open-questions.md`, `need_to_fix/*.md` | Agents add and close items |
| **Background** | No | `01`, `02`, `09`, `glossary.md`, `net-builder-optimization.md`, `guide/` | Free, but must not contradict a binding document |
| **Proposal / draft** | **No** | `proposals/**`, `user_guide/` (draft) | Accepted content is moved into a specification; the proposal is then marked |

**Precedence when two documents disagree:** Decision › Specification › Plan › Background › Proposal.
A disagreement is a defect: do not pick a side silently. Stop, record it in
[open-questions.md](open-questions.md) (or as a CR for UI items) and ask the owner.

`07-ui-ux.md` is a Specification only for what `docs/ui/` does not cover yet (see its header).

## 2. Single source of truth: where each topic lives

Each topic is specified in **one** place. Other documents link to it (with the section); they never copy
tables, formulas or numbers. A copied value goes stale and creates two truths.

| Topic | Only place | Notes |
|---|---|---|
| Layers, project references, dependency rule | [03-architecture.md](03-architecture.md) §2 | Enforced by `Dcad.Architecture.Tests` |
| Document state, commands, undo, canvas split | [03-architecture.md](03-architecture.md) §3–§4 | |
| Entities, fields, types, defaults | [04-domain-model.md](04-domain-model.md) | Planned model changes: [ui/core-changes.md](ui/core-changes.md) |
| Model invariants | [04-domain-model.md](04-domain-model.md) §5 | Implemented only in `DocumentValidator` |
| File format, schema version, migration | [05-file-format.md](05-file-format.md) | Golden files in `samples/`, `library/` |
| Net building, wire numbering, cross-references | [06-harness-engine.md](06-harness-engine.md) §1–§3 | |
| Harness assignment, routing, lengths, bundle diameter | [06-harness-engine.md](06-harness-engine.md) §4–§6 | |
| Report rows | [06-harness-engine.md](06-harness-engine.md) §7 | Printed layout: [13-shop-documents.md](13-shop-documents.md) |
| **DRC rule catalogue** (ids, severity, condition) | [06-harness-engine.md](06-harness-engine.md) §8 | A new rule is added there first |
| Library format and sharing | [14-library-sharing.md](14-library-sharing.md) | |
| Plugins, extension points, extension data | [15-extensibility.md](15-extensibility.md), ADR 0013 | |
| UI layout, controls, behaviour, shortcuts | [ui/](ui/README.md) | `07-ui-ux.md` only where `ui/` is silent |
| Typed command names and aliases (M5) | [07-ui-ux.md](07-ui-ux.md) §4 | Seeds `Commands.CadCommands`; replaced by SH-25 / SR-* at U2 |
| Build order, scope, "Done when" | [10-implementation-plan.md](10-implementation-plan.md); UI: [ui/PLAN.md](ui/PLAN.md) | |
| **Performance budgets** | The "Done when" column of the owning task in `10` | Measured deviations: [open-questions.md](open-questions.md) (e.g. D6) |
| Agent rules, conventions, definition of done | [11-agent-guide.md](11-agent-guide.md) | |
| Libraries and licences | [08-tech-stack.md](08-tech-stack.md) | |
| Terms (en ↔ vi) | [glossary.md](glossary.md) | UI labels: `en` / `vi` columns in `ui/**` |
| Unverified facts, open decisions | [open-questions.md](open-questions.md) | |
| Review findings per milestone | [need_to_fix/](need_to_fix/) | Closed files move to `need_to_fix/done/` |

**Do not move or rename numbered files.** Source code and tests cite them by path (about 120 references,
for example `docs/07-ui-ux.md section 4`). A rename needs a single commit that updates every reference
(`grep -rn "docs/" src tests`) and is approved by the owner.

## 3. No invented values

If a specification lacks something you need (a number, a default, a unit, a rounding rule, a tie-break
order, a message text, what happens on Esc), **do not choose one in code**. Either:

1. the answer follows unambiguously from a binding document — then cite it in the code comment or PR; or
2. add an item to [open-questions.md](open-questions.md) (`Agent proposes, maintainer decides`), state the
   value you propose, and wait (or, if the plan allows it, implement the proposal and mark it as provisional
   in the same item).

The same applies to engineering rules (electrical, harness, standards): dcad follows the rules written in
`06`; standards named only in background documents (IEC 81346, IEC 60617, SAE J1128, ISO 6722) are not
requirements until a specification quotes the exact rule.

## 4. What a specification must contain before implementation

A task or UI item is ready (`Ready` in `ui/PLAN.md`) only when the parts below that apply to it are written.
Missing parts are added to the specification first, not to the code.

### 4.1 Interactive tool (canvas tool, multi-step command)

| Part | Content |
|---|---|
| Purpose | One sentence; which plan task / item |
| Entry | How it starts (ribbon id, alias, shortcut, context menu) and what must be selected or open |
| **State transition table** | One row per (state, event): `State | Event | Guard | Action | Next state | Preview / prompt` — events include left / right click, drag, move, Enter, Space, Tab, Backspace, Esc, Delete, typed text, focus loss, document changed by another view, undo pressed mid-tool |
| Snap and constraints | Which snap targets, in which priority; Ortho / Alt behaviour |
| Result | The command(s) produced; **one undo step** per completed action; undo description text |
| Rejection | What is shown when the command is rejected (message en / vi), and the state after it |
| Acceptance | Given / When / Then scenarios, one per row group of the table |
| Tests | Which test classes cover the table (view-model tests without UI where possible) |

Example row: `RubberBanding | Esc | — | discard preview | Idle (tool stays) | prompt "Pick start pin"`;
second Esc in `Idle`: leave the tool (SH-14).

### 4.2 Document command (`IDocumentCommand`)

| Part | Content |
|---|---|
| Name and inputs | Record name, parameters with types and units |
| Preconditions | Which invariants of `04` §5 the input must satisfy; what is rejected and with which error |
| Effect | The change to the snapshot, field by field |
| Postconditions | What holds after the command (including derived data the UI expects to refresh) |
| Undo | Description text (`UndoDescription`); inverse is the previous snapshot |
| Tests | Success test + one test per violated invariant ([11-agent-guide.md](11-agent-guide.md) §4) |

### 4.3 Engine rule or algorithm

Inputs, output, formula, **units**, rounding, ordering / tie-breaks (determinism), behaviour on missing
data, and at least one worked example with numbers that becomes a unit test.

### 4.4 DRC rule

Id, severity, condition (exact), subject string (`device:{id}`, `wire:{id}` …, used for click-to-zoom),
message en / vi, suggested fix, positive and negative test. Added to `06` §8 before it is coded.

## 5. Language

English for every **binding** document (Decision, Specification, Plan, Rules, `open-questions.md`;
ADR 0009). Vietnamese appears there only as `vi` columns for UI labels and in [glossary.md](glossary.md).

Non-binding files written for the owner may be in Vietnamese: proposals (`proposals/`), code-review
findings (`need_to_fix/`, existing practice) and the draft user guide (`user_guide/`). Anything an agent
must follow is first written in English into the specification named in §2; a review finding that is
picked up becomes a task or plan row in English. Whether the final end-user guide is published in
Vietnamese is an open question (D7 in [open-questions.md](open-questions.md)).

## 6. Proposals

1. A proposal lives in `docs/proposals/` and is never binding.
2. Its status is shown in [proposals/README.md](proposals/README.md): Draft · Under review · Partly adopted ·
   Adopted · Rejected · Superseded.
3. Adopting means writing the content into the specification named in §2 (and an ADR if it changes a
   decision). Agents must not implement directly from a proposal.

## 7. Checklist for a commit that touches docs

- [ ] Every new rule, number or behaviour is in the one place §2 names; other files only link.
- [ ] Code and its specification change in the same commit; [11-agent-guide.md](11-agent-guide.md) §5 DoD.
- [ ] Relative links resolve (no links into untracked files from committed files, except `proposals/`).
- [ ] UI catalogue tables regenerated: `node docs/ui/tools/gen-md.mjs --check` passes.
- [ ] [README.md](README.md) index updated when a file is added, removed or changes class.
