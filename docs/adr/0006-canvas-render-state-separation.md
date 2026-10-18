# ADR 0006 — Canvas: separate rendering from interaction state

- Status: Accepted (2026-10-18)

## Context
CAD canvases become unmaintainable when drawing, selection, snapping and zoom/pan logic mix,
especially with tens of thousands of objects.

## Decision
- `Dcad.Canvas` (Skia only, no Avalonia): `Viewport`, `SceneBuilder`, `RenderItem`, `SpatialIndex`
  (R-tree), stateless `Renderer`, `InteractionState`, `SnapEngine`, `ITool` state machines.
- Two render layers: cached **base** (scene) and cheap **overlay** (selection, grips, snaps, previews).
  Mouse-move only repaints the overlay.
- `Dcad.Canvas.Avalonia` hosts the canvas; the unstable Skia lease API is used in one class only.
- The same renderer draws to screen, PDF (`SKDocument`), PNG and headless tests.

## Consequences
+ Testable rendering (snapshot tests) and tools (synthetic input); predictable performance.
− More types up front; incremental scene updates must be verified against full rebuilds.
