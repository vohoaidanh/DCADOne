# 03 — Architecture

## 1. Principles

1. **One model, many views.** Schematic sheets, harness drawings, tables and reports are
   views of one project document. Nothing is stored twice.
2. **Connectivity is explicit.** A wire references two pins. Connectivity is never inferred
   from geometry.
3. **Derived data is computed, not stored.** Nets, cross-references, wire lengths, bundle
   diameters and DRC results are recomputed from the document.
4. **All mutations go through commands.** Undo/redo, change notification and (later)
   scripting/macro recording build on that one mechanism.
5. **Core is UI-free and fully unit-testable.**
6. **Rendering is separated from interaction state** (ADR 0006).

## 2. Projects and dependency rule

```
                  ┌───────────────────────┐
                  │       Dcad.App        │  Avalonia shell, view models, dialogs
                  └──┬─────────┬───────┬──┘
                     │         │       │
   ┌─────────────────▼──┐  ┌───▼───────────────┐  ┌──────────────┐
   │Dcad.Canvas.Avalonia│  │  plugins/*        │  │  Dcad.Cli    │
   │ (control host)     │  │ (built-in plugins)│  └──────┬───────┘
   └───────┬────────────┘  └───┬───────────────┘         │
   ┌───────▼──────────┐    ┌───▼──────────┐              │
   │   Dcad.Canvas    │    │   Dcad.Sdk   │◄─────────────┤
   │ (Skia only, no   │    │ (public API) │              │
   │  Avalonia)       │    └───┬──────────┘              │
   └───────┬──────────┘        │                         │
           │          ┌────────▼───────────┐             │
           └─────────►│    Dcad.Engine     │◄────────────┤  (nets, cross-refs, harness, reports)
                      └──────┬─────────────┘             │
                      ┌──────▼─────────────┐  ┌──────────▼──────┐
                      │     Dcad.Core      │◄─┤ Dcad.IO.Project │
                      └────────────────────┘  └─────────────────┘
```

| Project | May reference | Must NOT reference |
|---|---|---|
| `Dcad.Core` | BCL only (incl. `System.Collections.Immutable`) | anything else |
| `Dcad.Engine` | Core | IO, Canvas, App, Avalonia, Skia |
| `Dcad.IO.Project` | Core | Engine, Canvas, App |
| `Dcad.Drawing` | Core (ADR 0022: free 2D drawing - tools, snaps, geometry of primitives) | Engine, Canvas, Sdk, IO, App, Avalonia, Skia, any module |
| `Dcad.Sdk` | Core, Engine, Canvas | Canvas.Avalonia, App, Avalonia (see open-questions D1) |
| `Dcad.Canvas` | Core, Engine, SkiaSharp | Avalonia, App |
| `Dcad.Canvas.Avalonia` | Canvas, Avalonia | App |
| `plugins/*` | Sdk, Core, Engine (+ own 3rd-party libs) | App |
| `Dcad.Cli` | Core, Engine, IO.Project, Canvas (PDF, no Avalonia; D-101), Sdk, plugins | Avalonia |
| `Dcad.App` | everything | — |

Enforced by an architecture test project (`tests/Dcad.Architecture.Tests`).

## 3. Document state and commands (ADR 0005)

- `ProjectDocument` is an **immutable** record graph using `ImmutableDictionary<Id, T>` /
  `ImmutableList<T>`. Every edit produces a new snapshot (structural sharing keeps it cheap).
- `DocumentStore` holds the current snapshot and the undo/redo stacks of snapshots.
- A **command** is a pure function `ProjectDocument → ProjectDocument` plus a description:
  ```csharp
  public interface IDocumentCommand {
      string Description { get; }
      CommandResult Apply(ProjectDocument doc, CommandContext context);   // context = part catalog
  }
  ```
- Built-in commands derive from `DocumentCommand`: they perform the change and its cascades, then
  `DocumentValidator` checks the result. The command is rejected only if it **introduces** a violation that the
  previous snapshot did not have, so a project loaded with errors stays editable. Invariants are defined once.
- A **transaction** groups commands into one undo step (e.g. "Place device + 3 wires").
- After each commit the store raises `DocumentChanged(oldSnapshot, newSnapshot, ChangeSet)`.
  `ChangeSet` lists added/removed/modified ids per entity type so views update incrementally.
- Derived data (`DerivedModel`: nets, cross-refs, harness assignment/routing, report rows) is computed
  by Engine from a snapshot and cached per snapshot. DRC is a separate pass: `DrcRunner` (in `Dcad.Sdk`)
  runs all registered `IDrcRule`s (plugins) over the snapshot + `DerivedModel`. **Correctness first**: v1 may recompute fully
  while under budget (300 wires < 50 ms); optimize incrementally only when measured.

## 4. Canvas architecture (ADR 0006)

Goal: tens of thousands of primitives, smooth pan/zoom, code that stays readable.

```
 DocumentStore ──snapshot──► SceneBuilder ──► Scene (render items + R-tree)
                                                   │
 InteractionState ─────────────────────┐          │
 (viewport, selection, hover, active    │          ▼
  tool, snap result, preview geometry)  ├──► Renderer (stateless)
                                        │     1. base layer (cached, redrawn on scene/viewport change)
 Tools (state machines) ◄── input ──────┘     2. overlay    (selection, grips, snap marks, previews)
     │
     └──► IDocumentCommand ──► DocumentStore
```

| Component | Responsibility | Notes |
|---|---|---|
| `Viewport` | world (mm, Y-up) ↔ screen (px, Y-down), zoom/pan | Pure math, unit tested |
| `SceneBuilder` | Document entities of one sheet → `RenderItem`s | Incremental via `ChangeSet` |
| `RenderItem` | Geometry + style + bounds + owning entity id | Symbols reuse a cached `SKPicture` per symbol definition |
| `SpatialIndex` | R-tree over item bounds | Hit-test, visible-set query, snap candidates |
| `Renderer` | Draws visible items for a viewport onto an `SKCanvas` | **Stateless**; same code for screen, PDF (`SKDocument`), PNG, headless tests |
| `InteractionState` | Viewport, selection, hover, snap result, tool preview | Plain observable object, no drawing code |
| `ITool` | State machine for pointer/keyboard events; emits previews and commands | `SelectTool`, `WireTool`, `PlaceDeviceTool`, `MoveTool`… |
| `SnapEngine` | Grid, pin, endpoint, midpoint, intersection snaps | Uses `SpatialIndex` |
| `CadCanvasControl` (Canvas.Avalonia) | Hosts rendering via Avalonia custom draw operation + Skia lease; forwards input | **Only place touching the unstable Skia lease API** |

Performance rules:
- Base layer re-renders only when scene or viewport changes; hover/preview repaint only the overlay.
- Level of detail: skip text below a pixel-height threshold; draw symbols as boxes when tiny.
- No per-frame allocations in hot paths (reuse `SKPaint`, `SKPath`).

## 5. Plugin strategy (ADR 0007)

`Dcad.Sdk` defines extension points (main ones below; full list, data rules and domain packs in
[15-extensibility.md](15-extensibility.md)):

| Interface | Purpose |
|---|---|
| `IDcadPlugin` | Entry point: `void Register(IPluginRegistry registry)` |
| `IImporter` / `IExporter` | File import/export (DXF, Excel, PDF, KBL…) |
| `IDrcRule` | One design rule |
| `IReportGenerator` | Tabular reports (wire list, BOM…) |
| `ICommandContribution` | Commands, menu items, aliases |
| `ISymbolGenerator` | Automatic symbol layouts |

Stages:
1. **v0.x — static registration.** Built-in plugins are normal project references registered at
   startup. Built-in features (PDF, Excel, DXF, basic DRC) are themselves plugins (dogfooding).
2. **v1.x — load from folder at startup.** One non-collectible `AssemblyLoadContext` per plugin,
   manifest `plugin.json` (`id`, `version`, `sdkVersion`, `entryAssembly`). Toggling needs restart.
3. **Maybe later — hot enable/disable.** Collectible `AssemblyLoadContext`. Requires the host to
   never keep references to plugin types (no static events, no cached delegates, removable
   registrations). Only if there is real demand.

## 6. Cross-cutting

- **Units:** millimetres (`double`) in the model; angles in degrees (symbols: multiples of 90 in v1).
- **Coordinates:** world Y-up; sheet origin bottom-left.
- **IDs:** typed ids wrapping `Guid` v7 (`Guid.CreateVersion7()`), serialized lowercase.
  Human tags (`K3`, `W1`, wire numbers) are separate, editable fields.
- **Localization:** `.resx` in App (and Sdk for shared strings); `en` and `vi` from day one.
- **Logging:** `Microsoft.Extensions.Logging` abstractions; file log in the user data dir.
- **Settings:** user settings JSON in the OS config dir; project settings inside the project.
- **Errors:** commands return `CommandResult` with validation errors for user mistakes; exceptions only for bugs/IO.
