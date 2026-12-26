# dcad — instructions for coding agents

dcad is an open-source (MPL-2.0), cross-platform desktop app (C# / .NET 10, Avalonia 12, SkiaSharp)
for automotive electrical schematics and wiring harness design.

## Start here

1. `docs/README.md` — index and decisions already made (do not re-litigate ADRs; propose a new ADR instead).
2. `docs/11-agent-guide.md` — **mandatory rules, conventions, definition of done.**
3. `docs/ui/README.md`, `docs/ui/PLAN.md` — the UI specification and the build order; what is decided changes only through a CR in `docs/ui/decisions.md`.
4. `docs/open-questions.md` — what is not settled; ask there instead of choosing a missing value.
5. `docs/build-history.md` — why something is as it is, step by step until 2026-12-26. Look things up there; do not read it through.

**Where we are:** the Schematic is built and waits for the owner's run of `docs/ui/acceptance.md` S9. Its screens go on changing (CR-55, CR-56); CR-57 is the work that
keeps that safe. Harness (U4) starts after S9 is signed off. During development the project file format changes in place, old projects are made again (CR-04, CR-57).

**Harness:** its design is `docs/harness/` (start at its README; own ADRs). `docs/harness/STATUS.md` says where we are, `steps/<step>.md` is the sheet to work from. Before the Studio
(mockup or code) is changed read `docs/harness/features.md`; after it run `node docs/harness/ui/check-features.mjs`; at the start and end of a step `node docs/harness/check-docs.mjs`.
No function leaves or moves its home in the menus without the owner (D-H81). A requirement's test carries `[Trait("Harness", "HR-nn")]`.

## Non-negotiable rules (full list in docs/11-agent-guide.md)

- Dependency direction: Core ← Engine ← Sdk / Canvas ← Canvas.Avalonia ← modules ← App. Core/Engine/IO never reference Avalonia or Skia. Modules never reference each other or the App:
  across modules only by command name or the Sdk. `Dcad.App/Plugins/BundledModules.cs` is the only App file that names a module.
- Device-centric model: wires reference pins (`PinRef`); connectivity is never inferred from geometry.
- Immutable document; every mutation is an `IDocumentCommand` (derive from `DocumentCommand`; invariants live in `DocumentValidator`); one action = one undo step (`Transaction`).
  Derived data (nets, lengths, DRC, cross references) is never persisted.
- Canvas: stateless renderer, separate interaction state; the Skia lease API in exactly one class.
- Project files: deterministic JSON per `docs/05-file-format.md`. Plugin/extension data is never dropped, even if the plugin is not installed (ADR 0013).
- Licenses: only MIT / Apache-2.0 / BSD / MPL-2.0; banned: GPL/LGPL/AGPL, Avalonia TreeDataGrid, FluentAssertions 8+, commercial MediatR/AutoMapper, Moq.
- MPL-2.0 header in every source file. English for code/comments/commits/docs; UI strings in `.resx` (en, vi), never a literal.
- Test-first for Core and Engine. Zero warnings, `dotnet format` clean, architecture tests green. Conventional Commits with DCO sign-off (`git commit -s`).
- **v1 scope = automotive only** (ADR 0014/0015). No features outside the plan; if the design looks wrong, stop and propose a doc/ADR change.

## One place per question

Ask these, never the fields behind them; most are kept by architecture tests (`PartsModelFunnelTests`). A second answer somewhere else is the defect.

| Question | Asked of |
|---|---|
| A device's pins, links, functions (with or without a part) | Core `DeviceParts` (`TryBody`), `DevicePins` |
| A part's functions, kind, pins, values | `PartFunctions.Of`, `PartKinds`, `PartPins`, `PartAttributes` |
| Values of devices and functions; I/O channels | `DeviceProperties`; `DeviceIo` (changed with `SetFunction`) |
| Splices, ground points, inline connectors, temporary devices | made only through `ConnectionDevices` (devices with no part) |
| What a placed symbol draws, and with which picture | `SymbolInstance.Functions` / `Draws` / `Only`; `SymbolResolver.ForInstance` / `ShownPins`; channel boxes and cards `ChannelBox`, `PlaceBox` / `SetBox` |
| A symbol's texts; its prefix, variant, standard | `SymbolTextFields`, `SetSymbolText`; `TagPrefixes`, `SymbolFacts` |
| Where a symbol is listed | `SymbolGroups.Of(catalog)`; changed through `SymbolArrangement` and `ILibraryService.EditSymbolGroups` (for finding only, nothing electrical reads it) |
| Whether a part fits devices | Schematic `PartAssignment.Fits`, Engine `PartMatch` |
| Numbers with a unit; wire sizes | `Quantity`, `Quantities`, `QuantityValue` (stored in the base unit, never a unit in the string); `WireSizes` |
| A signal's name | `Pages.SignalNames` |
| Fields of a page and its title block; revisions | `FrameFields` (`Of`, `ValueOf`, `WithPageValue`), `FrameFieldNames`; `RevisionTitleBlock`, `SetRevisions` |
| Whether a frame or block differs from the library; a project from its release | `PlotFrameCatalog.NewerThan` / `NewerBlock`; IO `ProjectFingerprint` |
| What comes along from another project, or goes to a library | `BringDefinitions`; Library `Upkeep.Promotion` |
| A wire's path | `WireRenderItem.Points` (never the document); router `WireRouter`, then `WireSpreader`; tools through `WirePreview`; moves `SheetMove`, `SymbolWireFollow` |
| Free 2D drawing: tools, snaps, grips, moving a shape | the kit `Dcad.Drawing` (`PrimitiveGrips`, `PrimitiveMove`), hosted through `IDrawingTarget`, `DrawingCanvasBinding`; the host decides what an edit means |
| What a search finds first; what is in hand; used and favourite | `CatalogSearch`; `SchematicPages.InHand`; Sdk `RecentlyUsed`, `Favourites` |
| Rows of BOM, I/O list, pinout, exports | Engine `Reports.ReportBuilder`, `Electrical`; texts `ReportText`; pages dcad draws itself: Canvas `GeneratedPages` |
| Derived data caches | key on `IPartCatalog.Revision` or the snapshot, never on the catalog object |

## Changing a screen

- **A component is made and edited on one page** (`NewPartViewModel`): open it through `PartEditorOpening.EditComponent` / `NewPartAsync`, never the large editor (*All fields…*). A part is
  edited through `PartEditSession` and named `IPartEdit`s. Pins as text: `PinNames`; runs `ChannelSeries`; a pasted table `PinTable`, what a pin is `PinKinds`; `PartChannels.PlainPin` = a pin
  nothing is drawn for. A symbol's points `SymbolPoints`, its checks `SymbolChecks`; symbols are drawn only in the symbol editor.
- **An action stands once.** Library page: the action table of `LibraryManagerViewModel`, groups `GroupMenu`, whole libraries in ⋯; frame editors `FrameEditorRibbon` over `Run` / `Actions`; a tab of a
  part `IPartSectionContribution`. A command is an `ICommandContribution` (or `PageCommands`), with `Values` when it asks for something the project has, and a place to press
  (`CommandPlacesTests`; one without goes on its list only with the owner).
- **Ribbon**: edit `docs/ui/schematic/schematic.data.js` (and a text in `schematic.help.js` for every new item), then `node docs/ui/tools/gen-app-ribbon.mjs` and `gen-md.mjs`; bind it in `SchematicRibbon.cs`.
- **Properties**: add fields to the `IPropertySectionContribution`s, never a second dialog; what editor a field needs is said by the field (`PropertyField`), a new kind is a template in `PropertyEditorTemplate`.
- **Look**: four files only - `Styles/ShellTokens.axaml` (sizes), `ShellTheme.axaml` (colours), `ShellStyles.axaml` (classes), `DialogTheme.axaml`; every dialog is a `DialogFrame`. Views use classes, never
  literal sizes or colours. Command icons are dcad's own (`docs/ui/tools/dcad-icons.mjs`).
- **Project tables** derive from `Electrical.ProjectTableViewModel`; editors of drawn elements stand on `Dcad.Modules.Library/Frames`. A tab that edits: `IEditHistory`, `ISaveableDocument` (with `IsEditing`).
- **Nothing fails unseen** (CR-57): a task not waited for goes to `BackgroundTask.Run`; what nothing caught ends in `CrashGuard` (autosave, `logs/errors.log`, a message). `WholeAppRun` fails on a binding that finds
  nothing; a grid's `Cells[i]` needs a type with an indexer of its own (not `IReadOnlyList` from a collection expression).
- **A file does not grow without end** (`FileSizeTests`, 800 lines): what is new goes into a class of its own with one task, as the parts of `SchematicPages`; the long ones may only get shorter.
- **Operations are counted** by `tests/Dcad.App.Tests/Effort` (a `Hand` that presses only what is on the screen): run it after a change of a screen; a job never gets longer without the owner. Find a field in a
  test by its name, not by its position.

## Commands (project-local SDK, nothing global)

```
./scripts/install-sdk.ps1 ; . ./scripts/env.ps1      # Windows (once, then per shell)
source ./scripts/env.sh                              # Linux/macOS/Git Bash
dotnet build dcad.slnx
dotnet test --solution dcad.slnx                     # Microsoft.Testing.Platform (global.json)
dotnet test --project tests/Dcad.App.Tests --filter-class "*.EaseTests"
dotnet format dcad.slnx --verify-no-changes
dotnet test --project tests/Dcad.Core.Tests --coverlet --coverlet-output-format cobertura --results-directory <dir>
dotnet run --project src/Dcad.App
```

Golden files (`samples/`, `library/`) change only with `DCAD_UPDATE_GOLDEN=1 dotnet test ...`; `DCAD_UI_SCREENSHOTS=1` writes pictures of the whole-app runs to `docs/ui/shots/S9`.
Library parts of real makers are entered by hand from a datasheet that `library/README.md` names.

## Where things are

- `Dcad.Core` model, commands, validation; `Dcad.Engine` nets, numbering, cross references, reports; `Dcad.IO.Project` files (`ProjectFormat`, `ProjectStorage`, `LibraryStore`, `AutosaveStore`).
- `Dcad.Sdk` what modules and plugins use: `IUiHost`, `Ui` contributions, `Library.ILibraryService`, `Drc`, `Reports`; `Dcad.Plugins.*` rules and formats.
- `Dcad.Canvas` rendering, tools, routing (no Avalonia); `Dcad.Canvas.Avalonia` its control, previews, `SymbolPinBoard`; `Dcad.Drawing` the 2D kit.
- `Dcad.Modules.Schematic`: `Pages` (`SchematicPages` = the open pages and its parts: `List`, `Navigation`, `Placing`, `Devices`, `Dialogs`, `Numbering`, `Checks`; `SheetEditorViewModel` = one page, `PageCommands`), `Navigation` (palette, pages, devices), `Properties`, `Devices`, `Wires`, `Electrical`.
- `Dcad.Modules.Library`: `Browser` (the Library page), `PartEditor` (`Editor/NewPartViewModel*`, `Editing` = plain C#), `Parts` (table for many), `PlotFrames`, `TitleBlocks`, `Upkeep`, `Sources`.
- `Dcad.App`: the shell (`MainWindowViewModel`, ribbon, docking, command line, settings), `ProjectSessionViewModel` (open, save, autosave), `Parts/LibraryService`, `Services/CrashGuard`.
