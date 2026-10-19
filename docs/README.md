# dcad — Design Documentation

dcad is an open-source (MPL-2.0), cross-platform desktop application for drawing
**automotive electrical schematics** and **deriving wiring harnesses** from them.

Status: **design phase — no code yet.** These documents are the source of truth for
the first implementation. A coding agent should read them in the order below.

| # | Document | Purpose |
|---|---|---|
| 1 | [01-product-vision.md](01-product-vision.md) | What we build, for whom, and what we do not build |
| 2 | [02-market-analysis.md](02-market-analysis.md) | Competitor tools, drawing paradigms, lessons learned |
| 3 | [03-architecture.md](03-architecture.md) | Layers, dependency rules, canvas design, plugin strategy |
| 4 | [04-domain-model.md](04-domain-model.md) | Entities, fields, invariants (the heart of the app) |
| 5 | [05-file-format.md](05-file-format.md) | Project file format v1 (JSON, git-friendly) |
| 6 | [06-harness-engine.md](06-harness-engine.md) | Net building, harness assignment, routing, lengths |
| 7 | [07-ui-ux.md](07-ui-ux.md) | Main window, documents, tools, command line |
| 8 | [08-tech-stack.md](08-tech-stack.md) | Verified libraries, versions, licenses, risks |
| 9 | [09-open-source.md](09-open-source.md) | License, repo layout, workflow, governance |
| 10 | [10-implementation-plan.md](10-implementation-plan.md) | **Milestones and tasks for the coding agent** |
| 11 | [11-agent-guide.md](11-agent-guide.md) | **Rules the coding agent must follow** |
| 12 | [12-harness-workflow.md](12-harness-workflow.md) | Step-by-step user scenario for creating harnesses |
| 13 | [13-shop-documents.md](13-shop-documents.md) | Printouts for harness workers (formboard, connector charts, cut list…) |
| 14 | [14-library-sharing.md](14-library-sharing.md) | Library format, packages, sharing, updates |
| 15 | [15-extensibility.md](15-extensibility.md) | Plugin package, extension points, domain packs (automation, panel) |
| — | [glossary.md](glossary.md) | English ↔ Vietnamese domain terms |
| — | [open-questions.md](open-questions.md) | Unresolved items, unverified facts |
| — | [net-builder-optimization.md](net-builder-optimization.md) | NetBuilder performance profiling & optimization blueprint |
| — | [guide/index.html](guide/index.html) | **Interactive HTML architecture handbook & project guide** |
| — | [adr/](adr/) | Architecture Decision Records |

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
