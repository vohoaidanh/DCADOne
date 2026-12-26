# dcad — Design Documentation

dcad is an open-source (MPL-2.0), cross-platform desktop application for drawing
**automotive electrical schematics** and **deriving wiring harnesses** from them.

Status: **in implementation** — M0–M5 done (see [10-implementation-plan.md](10-implementation-plan.md)); the
UI rebuild follows [ui/PLAN.md](ui/PLAN.md). These documents are the source of truth for the code.

**Before changing any document read [doc-conventions.md](doc-conventions.md)**: document classes and
precedence, the one place each topic lives, "no invented values", and what a specification must contain
(state tables for tools, pre/postconditions for commands, worked examples for algorithms).

## 1. Reading paths

| You are about to… | Read, in this order |
|---|---|
| Start on the project | `CLAUDE.md` → this file → [11-agent-guide.md](11-agent-guide.md) → [doc-conventions.md](doc-conventions.md) → [03-architecture.md](03-architecture.md) → [04-domain-model.md](04-domain-model.md) |
| Do a non-UI task (`Mx-Ty`) | The task row in [10-implementation-plan.md](10-implementation-plan.md) → the documents it links → [open-questions.md](open-questions.md) entries for that task |
| Do a UI step (`Ux.y`) | [ui/README.md](ui/README.md) → [ui/PLAN.md](ui/PLAN.md) (current step) → [ui/decisions.md](ui/decisions.md) → the HTML mockup + MD of the items |
| Change the model or file format | [04-domain-model.md](04-domain-model.md) → [05-file-format.md](05-file-format.md) → [ui/core-changes.md](ui/core-changes.md) → the ADRs it names |
| Add a DRC rule, report or calculation | [06-harness-engine.md](06-harness-engine.md) (catalogue and formulas) → [doc-conventions.md](doc-conventions.md) §4.3–4.4 |
| Add a dependency | [08-tech-stack.md](08-tech-stack.md) (allowlist) → [11-agent-guide.md](11-agent-guide.md) rule 8 / 14 |

## 2. Index

Class: **Dec** decision · **Spec** specification · **Plan** · **Rules** · **Track** tracking · **Bg**
background (not binding) · **Prop** proposal (not binding). Precedence and meaning:
[doc-conventions.md](doc-conventions.md) §1.

| # | Document | Class | Purpose |
|---|---|---|---|
| 1 | [01-product-vision.md](01-product-vision.md) | Bg | What we build, for whom, and what we do not build (non-goals) |
| 2 | [02-market-analysis.md](02-market-analysis.md) | Bg | Competitor tools, drawing paradigms, lessons learned |
| 3 | [03-architecture.md](03-architecture.md) | Spec | Layers, dependency rules, document state, canvas design, plugin strategy |
| 4 | [04-domain-model.md](04-domain-model.md) | Spec | Entities, fields, invariants (the heart of the app) |
| 5 | [05-file-format.md](05-file-format.md) | Spec | Project file format (JSON folder `*.dcad`, git-friendly) |
| 6 | [06-harness-engine.md](06-harness-engine.md) | Spec | Nets, wire numbering, cross-references, harness assignment, routing, lengths, bundle diameter, report rows, **DRC catalogue** |
| 7 | [07-ui-ux.md](07-ui-ux.md) | Spec (residual) | M5 command / alias table (§4), document types, selection model; layout superseded by [ui/](ui/README.md) |
| — | [ui/](ui/README.md) | Spec + Plan + Dec | **UI specification: HTML mockups + behaviour, build plan with gates, UI decisions** |
| 8 | [08-tech-stack.md](08-tech-stack.md) | Rules | Verified libraries, versions, licence allowlist, risks |
| 9 | [09-open-source.md](09-open-source.md) | Bg | Licence, repo layout, workflow, governance |
| 10 | [10-implementation-plan.md](10-implementation-plan.md) | Plan | **Milestones and tasks, "Done when", performance budgets** |
| 11 | [11-agent-guide.md](11-agent-guide.md) | Rules | **Rules the coding agent must follow, definition of done** |
| 12 | [12-harness-workflow.md](12-harness-workflow.md) | Spec | End-to-end user scenario for creating harnesses |
| 13 | [13-shop-documents.md](13-shop-documents.md) | Spec | Printouts for harness workers (formboard, connector charts, cut list…) |
| 14 | [14-library-sharing.md](14-library-sharing.md) | Spec | Library format, packages, sharing, updates |
| 15 | [15-extensibility.md](15-extensibility.md) | Spec | Plugin package, extension points, domain packs (automation, panel) |
| — | [doc-conventions.md](doc-conventions.md) | Rules | How documents are classified, where each topic lives, spec templates |
| — | [build-history.md](build-history.md) | Bg | What was built, step by step, until 2026-12-26 |
| — | [glossary.md](glossary.md) | Bg | English ↔ Vietnamese domain terms |
| — | [open-questions.md](open-questions.md) | Track | Open decisions, unverified facts, measured deviations |
| — | [need_to_fix/](need_to_fix/) | Track | Review findings per milestone (closed files in `done/`) |
| — | [net-builder-optimization.md](net-builder-optimization.md) | Bg | NetBuilder profiling and optimization blueprint (budget lives in M6-T9) |
| — | [guide/index.html](guide/index.html) | Bg | Interactive HTML architecture handbook |
| — | [proposals/](proposals/README.md) | Prop | Ideas under review; never implemented directly |
| — | [user_guide/](user_guide/README.md) | Prop | Draft plan of the end-user training guide (Vietnamese; open question D7) |
| — | [adr/](adr/) | Dec | Architecture Decision Records |

## Decisions already made

| Topic | Decision | ADR |
|---|---|---|
| Modeling paradigm | Device-centric, connection-explicit (not graphics-centric) | [0001](adr/0001-device-centric-model.md) |
| Language / UI | C# on .NET 10 LTS, Avalonia 12, SkiaSharp | [0002](adr/0002-dotnet-avalonia-skia.md) |
| License | MPL-2.0 (code), CC-BY-SA 4.0 (library data), CC-BY 4.0 (format spec) | [0003](adr/0003-license-mpl2.md) |
| Project format | Folder of deterministic JSON files, versioned schema | [0004](adr/0004-json-project-format.md) |
| State & undo | Immutable document snapshots + commands | [0005](adr/0005-immutable-document-and-commands.md) |
| Canvas | Render separated from interaction state | [0006](adr/0006-canvas-render-state-separation.md) |
| Plugins | Staged: static registration → startup loading → (maybe) hot unload | [0007](adr/0007-staged-plugin-loading.md) |
| Grid control | ProDataGrid behind a thin adapter | [0008](adr/0008-data-grid-control.md) |
| Repo language | English for code/docs; UI localized (vi, en) | [0009](adr/0009-english-in-repo.md) |
| Component library | Own dcad library format first; vendor importers deferred | [0010](adr/0010-own-library-first.md) |
| Library search | SQLite as rebuildable index only | [0011](adr/0011-sqlite-library-index.md) |
| Project portability | Used parts are embedded in the project | [0012](adr/0012-embed-used-parts-in-project.md) |
| Plugin data | Extension data on entities + plugin collections, unknown data preserved | [0013](adr/0013-plugin-extension-data.md) |
| Scope | Domain-neutral core; **v1 = automotive only**; automation & panel as later packs | [0014](adr/0014-domain-neutral-core-and-domain-packs.md) |
| ECU & networks | ECU/controller I/O and CAN/LIN/Ethernet networks are core in v1 | [0015](adr/0015-ecu-io-and-vehicle-networks-in-core.md) |
| Workspace modules | Schematic / Harness are built-in modules on Sdk contracts (workspace, ribbon data, document kinds, navigation tabs, representations, entity kinds); one `EntityRef` | [0016](adr/0016-workspace-modules-and-entity-identity.md) |
| Symbol library | Shared library symbols with pin maps in parts, embedded in projects; open part categories (pin maps superseded by ADR 0023) | [0018](adr/0018-symbol-library-and-part-artwork.md) |
| Wire routing | A wire drawing is Auto (path computed, no stored vertices) or Manual (the stored profile); the router lives in the Canvas | [0017](adr/0017-drawing-presentation-model.md) |
| Libraries | Ordered library sources with a writable user library, one live catalog, editing on a working copy, template parts for symbol-first drawing (template parts withdrawn by ADR 0023 §3) | [0019](adr/0019-library-sources-editing-and-templates.md) |
| Part-driven drawing | A role is drawn only by its symbol map or the generator (no inline part symbols, no category defaults); `defaultFor` on any part (withdrawn by ADR 0023 §3); schematic = shared symbols, harness / layout = the part's own shape; a part change matches pieces by function (§1 and part-own drawings superseded by ADR 0023) | [0020](adr/0020-part-driven-drawing-one-symbol-path.md) |
| Instance-bound symbols | A symbol instance is a role, a bound library symbol with its own pin map, or the generated box; I/O symbols and blocks bound to ECU / controller channels; one resolver (superseded by ADR 0023) | [0021](adr/0021-instance-bound-symbols-for-channels.md) |
| Drawing kit | Free 2D drawing is the shared kit `Dcad.Drawing` (Core only); mechanism in the kit, meaning in the host | [0022](adr/0022-shared-drawing-kit.md) |
| Parts, functions, devices | EPLAN's model: function types, symbols, product groups, parts with function templates; a device stores its functions and may have no part; no stand-in parts | [0023](adr/0023-functions-parts-and-devices-the-eplan-way.md) |
