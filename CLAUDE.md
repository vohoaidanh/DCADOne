# dcad — instructions for coding agents

dcad is an open-source (MPL-2.0), cross-platform desktop app (C# / .NET 10, Avalonia 12, SkiaSharp)
for automotive electrical schematics and wiring harness design.

## Start here

1. `docs/README.md` — index and decisions already made (do not re-litigate ADRs; propose a new ADR instead).
2. `docs/11-agent-guide.md` — **mandatory rules, conventions, definition of done.**
3. `docs/10-implementation-plan.md` — work milestone by milestone, task by task (task ids like `M1-T7`).
4. `docs/open-questions.md` — verification items (V1–V5) that belong to specific tasks.

## Non-negotiable rules (summary — full list in docs/11-agent-guide.md)

- Dependency direction: Core ← Engine ← Sdk / Canvas ← Canvas.Avalonia ← App. Core/Engine/IO never reference Avalonia or Skia.
- Device-centric model: wires reference pins (`PinRef`); connectivity is never inferred from geometry.
- Immutable document; every mutation is an `IDocumentCommand`; derived data (nets, lengths, DRC) is never persisted.
- Canvas: stateless renderer, separate interaction state; Skia lease API used in exactly one class.
- Project files: deterministic JSON per `docs/05-file-format.md`.
- Licenses: only MIT / Apache-2.0 / BSD / MPL-2.0; banned: GPL/LGPL/AGPL, Avalonia TreeDataGrid, FluentAssertions 8+, commercial MediatR/AutoMapper, Moq.
- MPL-2.0 header in every source file. English for code/comments/commits/docs; UI strings in `.resx` (en, vi).
- Test-first for Core and Engine. Build with zero warnings, `dotnet format` clean, architecture tests green.
- Conventional Commits with DCO sign-off (`git commit -s`), referencing the task id.
- **v1 scope = automotive only** (incl. ECU/controller I/O and CAN/LIN networks). Automation and panel layout are later plugins (ADR 0014/0015).
- Plugin/extension data must never be dropped, even if the plugin is not installed (ADR 0013).
- Do not add features outside the plan; if the design looks wrong, stop and propose a doc/ADR change.

## Status

Design phase complete (2026-10-18). Next: milestone **M0 — Repository bootstrap**.
