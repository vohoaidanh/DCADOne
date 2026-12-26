# dcad — instructions for coding agents

dcad is an open-source (MPL-2.0), cross-platform desktop app (C# / .NET 10, Avalonia 12, SkiaSharp)
for automotive electrical schematics and wiring harness design.

## Start here

1. `docs/README.md` — index and decisions already made (do not re-litigate ADRs; propose a new ADR instead).
2. `docs/11-agent-guide.md` — **mandatory rules, conventions, definition of done.**
3. `docs/10-implementation-plan.md` — work milestone by milestone, task by task (task ids like `M1-T7`).
4. `docs/open-questions.md` — verification items (V1–V5) that belong to specific tasks.
5. `docs/ui/README.md` — **UI specification** (HTML = layout, MD = behaviour) and `docs/ui/PLAN.md`, the only
   build order for UI work (steps U0…U5 with gates; frozen steps change only through a CR in `docs/ui/decisions.md`).
6. **Current work (2026-11-10): Schematic solidification, steps S2b … S9** - `docs/ui/PLAN.md` section S (steps, items,
   slices), CR-08 in `docs/ui/decisions.md`, ADR 0019, `docs/ui/core-changes.md` section F, and the item files
   `docs/ui/schematic/items/{symbol-first,library,part-editor,symbol-editor,productivity,outputs}.md`. S2c built 2026-11-14 (part-driven parts and symbols, ADR 0020; instance-bound I/O symbols, ADR 0021; devices drawn in pieces, `items/device-functions.md`; waits for the owner's gate). Reference parts `library/parts/ref/` and the trial drawing `samples/machine-24v.dcad` (24 V machine, 4 pages) done 2026-11-14. S2c gate passed 2026-11-14 (Done). S3 a built 2026-11-14: `Dcad.Sdk.Library.ILibraryService` / `IUiHost.Library`, App `Parts.LibraryService` (user sources from `AppSettings.LibrarySources`, then bundled, one `LivePartCatalog`; key derived-data caches on `IPartCatalog.Revision`, never on the catalog object). CR-10 (2026-11-14, owner): workbench v2 - navigators left (Project, Devices), Properties a right column, no tool strip (every tool on the ribbon), parts and symbols chosen in dialogs (DL-09, DL-10); S3 order a → e → b → c → d. S3 e1 built 2026-11-14 (shell regions; `IDocumentKind.ToolStrip` and `IWorkspaceContribution.NavigationShare` removed; plugin panels placed Right are right-column tabs). S3 e2/e3 built 2026-11-14 (mockup `docs/ui/schematic/workbench-v2.html` approved): left = Project (pages) + Devices (`Navigation.DesignTab*`: device ▸ pieces, a free piece dragged as the Sdk `Ui.PlacementRef`); Insert ▸ Symbol (PLACESYM, Y) and Insert ▸ Part (PLACEPART, P) open one selection dialog (`Navigation.CatalogSelectionViewModel`, rows from `CatalogRows`). S3 e4 built 2026-11-14: `LIBRELOAD` (SR-LIB-06); views over the catalog follow `ILibraryService.Changed`. CR-11 (2026-11-14): Library Manager v2 and a layered Library module (D-67…D-71: `Catalog` plain C#, one view model per region over a shared state, one action table; modules never reference each other - cross-module work by command name / Sdk). S3 b built 2026-11-14: `Dcad.Modules.Library` with Settings ▸ Libraries (`Sources.*`, page `library.sources`, `LIBSOURCES`), `IUiHost.ShowSettingsAsync`. S3 c built 2026-11-14: Library Manager (`library.manager`, `LIBRARY`; `Catalog` / `Browser` layers), `IUiHost.Settings` (`IModuleSettings`), `IDocumentKind.UsesWholeWidth`, `Dcad.Sdk.Library.CategoryNames` (use it, never a module's own copy), `Dcad.Canvas.Avalonia.SymbolPreview`. S3 d built 2026-11-14: Library Manager actions (one `LibraryAction` table), copy / duplicate, edit in place (Core `UpdateLocalPart` same-pins case, `RemoveLocalPart`); another module places by name: `PLACEPART <part id>` / `PLACESYM <symbol id>`. S3 accepted 2026-11-14. S3 f built 2026-11-14 (CR-12, D-72…D-75): the Properties column is a frame over Sdk `IPropertySectionContribution`s (`Dcad.Sdk.Ui.PropertySections`; the Schematic module's are `Properties.SchematicPropertySections`); New device is the module's (`Devices.NewDeviceViewModel` / `NewDeviceDialog`, `NEWDEVICE [<part id>]`, part from DL-10; `IUiHost.NewDevice` runs that command); `Dcad.App/Plugins/BundledModules.cs` is the only App file that names a module (architecture test). S4 structure D-76…D-81 (2026-11-14): the part editing is plain C# in `Dcad.Modules.Library/PartEditor/Editing` (`PartEditSession`, named `IPartEdit`s - edit a part only through them -, `IPartSaveStep` / `IPartSaveTarget`, `PartStarts`); screens are lists (`PartEditorSections.All`, `PartEditorActions`, `PartStarts.All`); the shell routes Undo / Redo / Save to an `IEditHistory` / `ISaveableDocument` tab. S4 a + b built 2026-11-14 (editor frame, General, Checks, New part, `EDITPART` / `NEWPART`, document kind `library.part`). CR-14 (2026-11-14, Proposed): the owner found the editor hard to use and set EPLAN and Siemens Capital as the reference apps from now on; S4 is re-planned as the component editor (`docs/ui/schematic/items/component-editor.md`, mockup `docs/ui/schematic/component-editor.html`, D-82…D-90: a part and its drawings in one document, Draw ribbon tab, one pin concept, S5 merged in). CR-14 approved 2026-11-14 ("ok, code"); S4 c built (`ComponentDraft`, `FunctionEdits`, `ComponentFunctions`, editor regions v2 on the page canvas, `EditorSelection`; Core `AddLocalSymbol`). S4 d built 2026-11-15 (drawing tools as state machines `Editing/DrawTools`, `SymbolEdits`, select / window / drag / R / M / Del, `GraphicSection`, contextual ribbon tabs `PartEditorRibbon` running `PARTEDIT <action>`, Sdk `RibbonContexts.Document(kind)`). S4 e built 2026-11-15 (`PinEdits`: pin tool N / pin row, mapping by clicking in `PinSection`, renames that follow, pin table paste / patterns / bulk rename, property texts K, links I). S4 f built 2026-11-15 (Core `PartDiff`, `UpdateLocalPart.PinMap` re-pins a used part's devices; `SavePreviewStep`; *Edit the symbol*; functions from a library symbol, *Generate box drawing*; symbol mode `library.symbol` / `EDITSYMBOL` / `NEWSYMBOL` via `Editing/SymbolMode` with SD-09 targets). S4 g built 2026-11-15 (component types `Editing/PartTypes` behind `IPartStart` options / `CreateDraft`, `ConnectorNumbering`; Core `AttributeDef`, `library/attribute-defs.json`, `ILibraryService.AttributeDefs`, Attributes and Template sections, `AttributeChecks`). S4 h built 2026-11-15 (`Editing/PathGeometry` - paths are editable geometry; `Editing/SvgImport`; graphics from a symbol; K-01…K-08 as tests). S4 built (a…h); waits for the owner's acceptance (acceptance.md row S4). S6 built 2026-11-15 (Core `LibraryUpdates`, `UsedParts.Unused`, `UpdateLocalSymbol` / `RemoveLocalSymbol`, `UpdateLocalPart.DropWires`; IO `LibraryPackage`; Sdk package members of `ILibraryService`; Library `Upkeep/` - `UPDATEPARTS`, `PURGEPARTS`, `WHEREUSED`, promote, `LIBEXPORT` / `LIBIMPORT`). Next: S7. CR-13 (lifecycle, families) deferred by the owner 2026-11-15. CR-15 (I/O kind and channel columns in the pin table) built 2026-11-15. CR-16 (component studio, D-91…D-100, owner: "ok, tiến hành") built 2026-11-15 as step R (R1…R9): `IDocumentKind.RibbonTabs`; editor header; `RenderOptions.Board`; drawing cards and copy on write (edit drawings only through `PartEditorViewModel.ApplyDrawing`); palette; pin grid (`PinGrid`, `PinCells`, `PinEdits.PlaceExistingPin`); Properties cards (`AdvancedSection`); `BoxDrawing.DrawGroups` / `PinGrouping`; New component gallery; Library page cards and filter chips (`FilterChips`, `status:` / `is:attention`). Gates of S2b, S4, S6 and R passed 2026-11-15 (owner: "tạm Ok"); R follow-ups built (Create / Save and place, drag a Library card onto a page through the Sdk `Ui.PlacementText` and `Dcad.Canvas.Avalonia.RowDrag`, Recently used - one list per settings, `Browser.RecentlyUsed.For`, counted only when a page took the item -, move a pin between own drawings (only drawings one role draws; a box is drawn again only while it is as generated), Changes). CR-17: studio look of the Library screens (`Dcad.Modules.Library/Styles/StudioStyles.axaml`, Sh* studio keys in `ShellTheme.axaml`; the rest of the app keeps its style for now). CR-18: **S8 (outputs) next, then S7**, then S9. S8 a…d built 2026-11-15/16: Engine `Reports.ReportBuilder` (RP-03), PDF / print (`Dcad.Canvas` `PdfExporter`, shell `Output/`, D-101), Wires table editing (RP-06), BOM table `schematic.bom` and Export tables (D-102: Sdk `Dcad.Sdk.Reports` - `IReportRenderer`, `ReportText` for every report text in an export's language, built-in `CsvReportRenderer`; `IPluginRegistry.ReportRenderers`; `Dcad.Plugins.Excel` adds xlsx; a module's table asks by `EXPORTTABLES <report id>`). S8 e: `RENUMBER` / `RN` = wires (Engine `WireNumberer.Renumber`, `Wires.RenumberViewModel`), `LOCKNUMBERS`; pages are `RENUMBERPAGES` (D-103). S8 f: `dcad-cli` = `Dcad.Cli.CliApp` (drc, export pdf, export tables; plugins through `PluginRegistry`), table files through Sdk `ReportFiles`, reports by id `ReportBuilder.Build`. S8 g: Output ribbon tab, File ▸ Export page (`BackstageExportChoice`). **S8 built (a…g), waits for the owner's gate.** S7 built 2026-11-16 (a…g: ribbon open ends with Sdk `IRibbonToggle` D-104, settings pages ST-01…ST-07 as module settings `Settings.SchematicSettings` / generic `SettingsForm` D-105, U3 leftovers, localization - `SchematicStrings.Said`, Core `DescriptionKey` / `DescriptionArguments`, `DocumentStore.Describe`, App `UndoDescriptions.resx`, architecture `NoUserLiteralsTests` D-106 -, `IUiHost.RepeatWith` / edit in place D-107 (its Quick insert removed by CR-37), Canvas `PinFacing` for insert into wire and facing pins, drag-copy, chain wires, RETAG); left: *Image* (CORE-B6) and DP-12. **Both wait for the owner's gates; next: S9.**
   S9 (2026-11-19/20): DP-12 (ground symbol style), the agent's run (`S9ScenarioTests`), and CR-19 from the owner's run: Core
   `Quantity` / `Quantities` / `QuantityValue` (number attributes name a quantity, values stored in its base unit; parse and
   show through them, never with a unit in the string), `StandardAttributes`, `Part.OwnAttributes` / `ShownTexts`,
   `FreeAttributes`; a placed symbol's texts by field - `SymbolInstance.Texts`, `TextField`, `SymbolTextFields` (the one
   place that decides what a symbol shows), command `SetSymbolText`; old keys and `dcad.ui.text.*` read once in IO
   (`LegacyAttributes`, `LegacySymbolTexts`).
   CR-22 (2026-11-22): a picked symbol text turns with R, a double click opens Text properties (preview, scopes); fonts
   Inter, Roboto Condensed, JetBrains Mono (OFL); `TextStyle.Frame` / `Mask`. CR-23: Locations dialog (edit in place, move
   devices on removal), `NewProjectDefaults` (company locations and units for new projects, `IUiHost.NewProjectDefaults`),
   DRC DATA007. CR-24: `ProjectSettings.Units` / `DisplayUnits`, Core `WireSizes` (mm² / AWG - format and read wire sizes only
   through it), Settings ▸ Units.
   CR-25 (2026-11-23, built): one Properties dialog in the shell over the property contributions (D-109,
   `IUiHost.ShowPropertiesAsync`, `PropertyContent.Pages`; Device / Wire properties dialogs removed - add fields to the
   contributions, never a second dialog); editors told by the field (D-110: `PropertyField.IsToggle` / `Suggestions` / `Unit`,
   shared `Views.PropertyFieldList`); the dialog look `Border.dlgHeader` / `dlgFooter`, `Button.primary`, `ListBox.dlgNav`,
   `TabControl.dlg` (ShellStyles); the on-screen title block from the project; Devices table filter / group / columns;
   Settings grouped by `ISettingsPage.Scope` with search (`SearchTerms`).
   CR-26 (D-111): restyle in four files only - `Styles/ShellTokens.axaml` (sizes), `ShellTheme.axaml` (colours),
   `ShellStyles.axaml` (classes), `DialogTheme.axaml` (the template of `Dcad.Canvas.Avalonia.DialogFrame`, which every
   dialog window is); views use classes / tokens, never literal sizes or colours (`NoHardCodedStyleTests`).
   CR-27 (D-112): command icons are dcad's own, drawn in `docs/ui/tools/dcad-icons.mjs` as layers painted by role
   (`IconRole`, theme brushes `ShIcon<Role>Brush`), chosen per command id; Material Symbols only for the chrome.
   CR-28 / CR-29 (owner's reviews): field hints (`PropertyField.Hint`), colour + stripe drop-downs, Pins shown as a pin
   list; GROUND places at once (no question); ribbon tooltips say how to use each item - texts in
   `docs/ui/schematic/schematic.help.js` (`<item key>_Help`), add one for every new ribbon item.
   CR-30: a command that asks for something the project has offers it - `ICommandContribution.Values` / `IUiHost.Ask(...,
   values, ...)` (Sdk `CommandValue`), listed in the "/" box and the question dialog; give values to every new such command.
   CR-31: ECU pinout, I/O list, Networks tables (PINOUT, IOLIST, NETWORKS); rows built in `Dcad.Engine.Electrical` (the one
   place for a channel's load and status - ELEC003 reads it), reports `io-list` / `pinout` / `networks`; a new project table
   derives from `Electrical.ProjectTableViewModel` and uses the table look (`tableBar`, `chip`, `pill`, `emptyState`).
   CR-32: a signal name lives on the wire and is drawn as its labels - change it only through `Pages.SignalNames`
   (Properties, Wires table, LABEL, SIGNALNAME); `DrawingSettings.ShowSignalNames`; `PropertyField.Clearable` = "(none)";
   page shapes have grips (`Dcad.Canvas.Rendering.ShapeHandles`) and are picked on their edge when unfilled.
   CR-34 (2026-11-24, page templates managed / designed per company, owner approved; order T1 blocks → T2 library → T3
   management page → Image → T4 visual editor → T5 → T6): T1 built - a page template's title block and any revision table are
   data (`SheetTemplate.Blocks`, Core `Model/Pages`; empty = the standard title block), drawn by `Canvas/Rendering/Blocks`
   painters, file form in IO `SheetTemplateMapper` / `PageBlockMapper`; a cell's text is made only by `BlockContent`.
   T2 + T3 built 2026-11-24: library `templates/<ns>/<name>.json` (`TemplateFile`, `ILibraryService.Templates` / `SaveTemplate`,
   `TemplateValidator`), a page takes a copy into its project (`Pages.PageTemplates`); page `TEMPLATES` / `NEWTEMPLATE` in
   `Dcad.Modules.Library/Templates` (`TemplateCatalog`, `TemplateOperations`, `TemplateDraft`, form + cards, `TemplateThumbnail`).
   CR-35 (2026-11-24, owner: "làm như Eplan"): the page template is renamed **Plot frame**; it splits into a page format
   (paper, margins, reference grid), title blocks (library items of their own) and drawn elements (line, polyline, rectangle,
   circle, arc, text with `{expressions}`, image) edited in a drawing editor; `CellBlock` / `TableBlock` go away. Steps 1 and 2 built (CR,
   `Core/Model/Frames`, `Canvas/Rendering/Frames`, IO `PlotFrameMapper`, `plotframes/`); Image, the editor and the title block library follow.
   ADR 0022 (2026-11-25): free 2D drawing is the shared kit `Dcad.Drawing` (Core only) - `IDrawTool` / `DrawTools`, `DrawSnap`,
   `PrimitiveGeometry`, `PathGeometry`, `SvgImport`, `DrawingStrings`; mechanism only, the host decides what an edit means. Use it,
   never a module's own copy; the symbol-only bounds are the Library's `SymbolGeometry`. D1, D2a, D2a' built (controller; host contract `IDrawingTarget` - items by stable id, `Review` / `Area` / tools / `Candidates` are the host's rules, never the kit's); D2b built: `Dcad.Canvas.Avalonia.DrawingCanvasBinding` is the one adapter from a canvas to the controller; the plot frame editor hosts it (`FrameDrawing`, `FrameShapes` map elements to shapes - frame elements stay their own model; `ElementFields` = the selected element's Properties). D3 built: CR-35 step 7 - `titleblocks/` library items, the title block editor, title blocks placed / moved / updated in a plot frame, a Title blocks tab; editors of drawn elements share `Dcad.Modules.Library/Frames` (`EditSession<T>`, `EditorField<T>` tables, `ElementDrawing<T>`, `DrawingEditorViewModel`, one `DrawingEditorView`) - build a new one on them, never a copy. CR-35 step 6 built 2026-11-30: polyline / circle / arc elements, grips from the kit's `PrimitiveGrips` (the one grip geometry - `Dcad.Canvas.Rendering.ShapeHandles` reads it; `Dcad.Canvas` may reference `Dcad.Drawing`). CR-35 step 8 built 2026-11-30: change-frame warning (`Pages.PageFrameFit`), `NewProjectDefaults.PlotFrameId`, cover frame `dcad/a3-cover`, Contents pages drawn by Canvas `Rendering.GeneratedPages` (derived, never stored). D4 built 2026-12-01: the component editor
   draws on the controller (`PartEditorViewModel.DrawingHost`; the editor keeps only its connection modes, R / M and Esc past the drawing).
   CR-35 step 6 finished 2026-12-01: object snaps (`ObjectSnaps`, host points `IDrawingTarget.SnapPoints`, on / off = SNAP F3 through
   `FollowObjectSnaps`), typed points (`TypedPoint`: `25`, `25<90`, `@10,5`, `120,40` + Enter), copy with a step / align / order / lock
   (`CopyWithStep`, `Align`, `BringToFront` / `SendToBack`, `Lock`; `FrameElement.Locked`). The default print language is English.
   Left of CR-35: the Image element (logo), deferred by the owner.
   CR-36 (2026-12-01, approved "Cứ làm theo ý bạn đề xuất"): plot frames and title blocks by task - use a frame (one dialog),
   make one (three steps), design it (ribbon tab, structure list, title block gallery, Placeholder tool), one-hop library updates;
   order a…g. Slice a built: Schematic `Pages.PlotFrameDialog` over `Pages.PlotFrameChange` (one step), `PLOTFRAME [<id>]`, page
   right-click, SR-PAGE-09 *More plot frames…*; `PlotFrameCatalog` is in `Dcad.Sdk.Library` (one list for every module).
   Slice b built: *New plot frame* in three steps (Library `PlotFrames/Creation`, `NewPlotFrameViewModel`); the CR-34 form and
   *Edit* are gone - page format and names are edited in the editor only.
   Slice c built: the frame editors' contextual ribbon tab (`Frames.FrameEditorRibbon`, `FRAMEEDIT <action>` over
   `DrawingEditorViewModel.Run` / `Actions`) and a Structure list (`Frames.StructureNode`); add an editor action there, never a button.
   CR-37 (2026-12-05, built): one Insert dialog with Part / Symbol tabs (`CatalogTab`, `SchematicPages.InsertAsync`; the ribbon's
   Insert and the Insert key run `PLACEPART`; Quick insert DP-01 removed by the owner);
   Place device / New device on the Devices ribbon tab; *Assign part…* for several devices (`Devices.PartAssignment`, whose `Fits` is
   the one compatibility rule of Change part and Assign part). CR-36 d…g are built (2026-12-19).
   CR-39 (2026-12-18, built): the Insert dialog's look - `CatalogCategory` tree, table columns per tab (`CatalogColumns`, rows from
   `CatalogRows`), filter, `SymbolPreview.IsDetailed`, rotation into the hand; a symbol's Standard / Variant are derived, never stored.
   CR-40 (2026-12-18, approved; `items/symbol-groups.md`, slices a…f before P11): where a symbol is listed is library data - `symbol-groups.json` of each
   library, laid over each other by library order; ask only Core `SymbolGroups.Of(catalog)` (`PlaceOf`, `Path`, `IsHidden`; architecture test).
   Groups are for finding only: nothing electrical, no report and no project reads them (a block that supplies current says `FunctionDefinition.Source`).
   Slices a…d built (d: `Dcad.Sdk.Library.RecentlyUsed` / `Favourites`, one list for Insert and the Library page; only
   `SheetEditorViewModel.ItemInHand` says what was used); e built (27 symbols; a tag letter comes from the libraries: `TagPrefixes.For(catalog, …)` reads the product
   group's `tagPrefix`, and a function type no group starts with names its group in `startsIn`), waits for the owner's look; F3 batch (a) built 2026-12-19 (61 fuse and breaker parts in `library/parts/generic`, `BundledPartsTests`); next: the gate of P, then batch (b) relays. What is left of Schematic, in order: `docs/ui/schematic-finish-plan.md`.
   CR-41 (2026-12-18, built = slice c): the Library page lists libraries and groups apart; *Arrange groups* edits the symbol groups in the tree
   (Library `Browser/Arranging`) - change them only through Core `SymbolArrangement` and `ILibraryService.EditSymbolGroups` (what a library
   above decides is refused, never written). A tab that edits something of its own only at times says so by `IEditHistory.IsEditing` /
   `ISaveableDocument.IsEditing`.
   CR-42 (2026-12-18, built): the Library page after the owner's picture - tabs Symbols / Parts / Groups at the head of the left
   pane (CR-43; the last = the arranging state), one toolbar, table first, bottom bar. A symbol's prefix, variant and standard come only from Core `TagPrefixes` / `SymbolFacts`.
   CR-44 (2026-12-18, built): symbol groups are made, renamed (typed in the tree) and moved by the right-click menu of the left pane
   (Library `Browser/Arranging/GroupMenu`); add a group action there, never a toolbar button.
   CR-45 (2026-12-19, built): the left column's look - navigators use the `nav*` / `segments` classes of ShellStyles; the Devices
   navigator's segments are `DesignTabViewModel.Views`.
   CR-46 (2026-12-19, built): the title block decides the fields - which fields a page has and what their values are come only from Core
   `FrameFields` (`Of(frame)`, `ValueOf`, `WithPageValue`; never read `Sheet.TitleBlock` or a frame's text yourself), names from Sdk
   `FrameFieldNames`; rows of a page `Pages.PageFields`; a company's own field is defined in `TitleBlock.OwnFields`.
   SE-10 mended 2026-12-19: what a piece of another project needs comes only through Core `BringDefinitions`; a shape is moved only by `PrimitiveMove.MovedBy`.
   CR-47 (2026-12-19, built): the path of an Auto wire depends on the page - `Routing.WireSpreader` moves it off the wires it lies on, after the router; a tool's
   preview goes through `Tools.WirePreview`; off with `DrawingSettings.KeepWiresApart`. Rules: `items/routing.md`.
   The gate of P passed 2026-12-19. F3 batches (b)…(g) have a first selection (2026-12-19): parts of real makers in `library/parts/<maker>/`,
   entered by hand from a datasheet that `library/README.md` names (a test checks it); a part nobody checked stays out. CR-48 (2026-12-19, built): revisions are made by `RELEASE`, the shell's
   (`Dcad.App/Output/Release*`, `RevisionWatch` = status bar); Core `ReleaseRevision` / `CorrectRevision` / `TakeBackRevision`; whether a project has changed since = IO
   `ProjectFingerprint`, never a comparison of your own. CR-49 (plugins, splitting the large view models) is Proposed: not to be built before the owner approves.
   CR-36 d…g (2026-12-19, built = F5): title blocks are put on a plot frame from the gallery (`PlotFrames/Editor/TitleBlockGallery*`; where one goes = `TitleBlockPlacing`), a
   placed one opens in its editor (`TitleBlockEditorOpening.OpenPlaced`; a frame's own copy is saved back into the open frame); what a save of a block does to the frames that
   use it = `TitleBlocks/TitleBlockUse`; whether a frame or block is not as in the library = Sdk `PlotFrameCatalog.NewerThan` / `NewerBlock`, never a comparison of your own.
   F6 (2026-12-19, built): `SheetKind.DeviceList` (`NEWDEVICELIST`) is drawn by Canvas `GeneratedPages` like Contents - add a page dcad draws by itself there; parts and
   symbols of the project go to a library only through Library `Upkeep.Promotion` (`PROMOTE`); `VehicleSizedProjectTests` measures the app on 3 000 devices / 10 000 rows.
   F7 (2026-12-19): the S9 script is rewritten and run by the agent (`S9ScenarioTests`, `RibbonSweepTests` over `WholeAppRun`, in en and vi); a design rule's text is in the plugin's
   `DrcStrings` resx, made by `DrcText.Of`. **Waits for the owner's run of acceptance.md S9; U4 only after the sign-off.**
   CR-50 (2026-12-19, built): a placed symbol may be a channel box that draws several functions of its device (`SymbolInstance.Box`; a controller's channels, some on each page) -
   ask which functions a symbol draws only through `SymbolInstance.Functions` / `Draws`, never `Function` alone; the drawing is Core `ChannelBox` behind `SymbolResolver.ForInstance`; channels go
   in and out with their wires only through `PlaceBox` / `SetBox`; the dialog is `Pages/Boxes`. A row of Properties makes only the editor it needs
   (`Views.PropertyEditorTemplate`) - a new kind of editor is a template there, never one more hidden control in the row.
   CR-51 (2026-12-20, built): an I/O channel placed alone is a card = a channel box of one channel (`ChannelBox.Card` / `IsCardOf`), never turned: R changes its side; ask for
   the one function a symbol draws through `SymbolInstance.Only` / `WithOnly`; what a box says of a channel are the fields `TextField.Channel` (`ChannelFact`).
   CR-52 (2026-12-20, built; slices a, b, c): the revision history is a part of dcad's title blocks (Core `RevisionTitleBlock`, the size by page format through `For`), one list per
   project, every row edited by hand in Project properties (`REVISIONS`, Core `SetRevisions`; `CorrectRevision` / `TakeBackRevision` are gone). Slice b:
   *New symbol* is one dialog (Library `NewSymbolViewModel`, `SymbolStarts`), the symbol editor a screen of its own (`SymbolEditorView`, drawing only) over the same
   `PartEditorViewModel`; which points a symbol still needs, the next pin's name and pins taking another type's names come only from `SymbolPoints`; its checks are
   `SymbolChecks`, never a part's. Slice c: *New part* is three steps that save the part themselves (Library `NewPartViewModel`, its pieces `PartPieceViewModel`); a kind is an
   `IPartStart` or any product group that starts with a function (`PartStarts.OfGroup`); a new part stores no link its blocks give, and its values through
   `PartAttributes.WithValue`. *Draw a new one* goes to the symbol editor and back to the same dialog (`PartEditorOpening`).
   CR-53 (2026-12-20, built): in *New part* a function whose type has `io` is a line of the channel table (`NewPartViewModel.Channels`, `PartChannelViewModel`), added by the
   run (`NewChannelsViewModel`), never a piece with a picture; names, pins and ranges that count up come from `Editing/ChannelSeries`;
   a pin's text is read and written only through `Editing/PinNames` (`X2.5` = connector X2, made by naming it).
   CR-55 (2026-12-26, built): what the eye sees the hand can work - the left column opens on the palette (`Navigation/PaletteViewModel`), Home holds every drawing tool (no Insert
   tab), a component is made and edited on one page (`NewPartViewModel`, `EDITCOMPONENT`; pins typed on the picture by Canvas.Avalonia `SymbolPinBoard`), pieces of a part follow
   each other. The number of operations is measured by `tests/Dcad.App.Tests/Effort` (a `Hand` that presses only what is on the screen): run it after any change of a screen; a job
   never gets longer without the owner. What a search finds first = `CatalogSearch`; what is in hand = `SchematicPages.InHand`.
   CR-56 (2026-12-26, built): a component is edited only on the page it is made on - open it through `PartEditorOpening.EditComponent`, never the large editor (*All fields…*). Every pin of
   a controller is a line of its table (`PartChannels.PlainPin` = nothing is drawn for it); a pasted pin table is read by `Editing/PinTable`, what a pin is by `Editing/PinKinds`. An action of the
   Library page stands once, in its toolbar; what concerns whole libraries is in ⋯, not on the ribbon. A grid's `Cells[i]` needs a type with an indexer of its own.
   **Step P (2026-12-05, branch `feat/parts-model`, ADR 0023, CR-38, plan `docs/ui/parts-work-plan.md`): parts, functions and
   devices the EPLAN way** - function types and product groups as library data, parts with function templates and no
   drawing, devices that store their functions and may have no part, no stand-in parts; funnel first (one class per
   question, ADR 0023 §4), swap second; the bundled parts are dropped and rebuilt one by one (P11). ADR 0023 §8 (2026-12-12):
   a function type is a function block with its own links and technical-data fields; a part is pins + blocks with values
   (`PartFunction.Values`); I/O lives only in the block (`PinDef.Io`, `Device.IoAssignments` go); plan P6 a/b/c, P7. P6 b built: read a part's functions only through Core `PartFunctions.Of` (the one-block rule; architecture test), a function's symbol through `SymbolResolver.SymbolOf` (optional: the block's first symbol), a device's links through `DevicePins.Links` (blocks' links + the part's bridges); pins have a `Role`. P6 c1/c2 built: read any device's pins, links and functions through `DeviceParts.TryBody` (a device with no part is a part made of its own functions); splices, ground points, inline connectors and temporary devices are devices with no part, made only through Core `ConnectionDevices` (no built-in parts, no dynamic pins, no pin subsets - a placed symbol draws a function). P6 c3 built: an ECU channel is a device function whose block has `io` - read channels only through Core `DeviceIo` (`DeviceChannel`: kind = the function's type, name / limits = the part function, signal / load / notes / `loadCurrent` = the device function); edit them with `SetFunction` (no `PinDef.Io`, `IoAssignments`, `AssignIo`). P6 c4 built: a symbol drawn first makes a
   device with no part and one function of its block (Core `SymbolFirst`; no template parts, `DefaultFor` or `DerivedFrom`);
   read device and function values only through Core `DeviceProperties` (a device's value = the first number field of its
   blocks; architecture test); `SymbolInstance.Symbol` is the library symbol a function was drawn with (`SymbolResolver.KeepChoice`
   when it moves); a device with no part takes more functions (*K1 · add …*) and a part by block (`PartMatch`). It comes
   before CR-36 d…g. P7, P8 and P9 built 2026-12-13: Library ▸ Parts (`library.parts`, `PARTS`; part table `Parts/Table`,
   detail tabs are Sdk `IPartSectionContribution`s - add a part tab there, never in the page), product groups and function
   types of a user library as table pages (`PRODUCTGROUPS`, `FUNCTIONTYPES`). P10 built 2026-12-13: the part editor has no drawing (its
   canvas previews the symbols its functions are drawn by; drawings are made only in the symbol editor, `EDITSYMBOL`); docs
   follow ADR 0023; `MachineScenarioTests` rebuild `machine-24v` part-first and symbol-first. **Waits for the owner's gate; next: P11.**
   Harness (U4) starts only after S9 is signed off. **Harness (from 2026-12-23): its design is written anew in `docs/harness/`
   (start at its README; its own ADRs in `docs/harness/adr/`); older harness documents are only sources until replaced there. Before the Harness Studio
   (mockup or code) is changed read `docs/harness/features.md`, after it run `node docs/harness/ui/check-features.mjs`: no function leaves or moves its
   home in the menus without the owner (D-H81). **Harness work goes step by step: `docs/harness/STATUS.md` says where we are, `plan.md` how a step goes, `steps/<step>.md`
   is the sheet to work from; a requirement's test carries `[Trait("Harness", "HR-nn")]`; run `node docs/harness/check-docs.mjs` at the start and end of each (D-H86). Three milestones, the first harness on paper first (D-H101);
   anything about whole harnesses is tried on the reference machine too: `docs/harness/reference-machine.md`, `ui/studio.html?machine=telehandler`.**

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

## Commands (project-local SDK, nothing global)

```
./scripts/install-sdk.ps1 ; . ./scripts/env.ps1      # Windows (once, then per shell)
source ./scripts/env.sh                              # Linux/macOS/Git Bash
dotnet build dcad.slnx
dotnet test --solution dcad.slnx                     # Microsoft.Testing.Platform (global.json)
dotnet format dcad.slnx --verify-no-changes
dotnet test --project tests/Dcad.Core.Tests --coverlet --coverlet-output-format cobertura --results-directory <dir>
dotnet run --project src/Dcad.App
```

## Status

M0, M1 (core model, commands, undo, validator), M2 (project file IO, library store, sample project),
M3 (Engine: nets, derived-model cache, wire numbering, cross-references, DRC framework + basic rules) and
**M4 (Canvas core: viewport, R-tree spatial index, scene builder, default symbol generator, Skia renderer,
interaction state, snap engine, tools, 10k-item benchmark, Sdk canvas contribution interfaces)
implemented 2026-10-19**. M5 in progress (**M5-T1 Canvas host, M5-T2 Shell, M5-T3 Project lifecycle,
M5-T4 Command system, M5-T5 Device manager grid, M5-T6 New device dialog done 2026-10-21, M5-T7
Schematic editing, M5-T8 Properties panel, M5-T9 Selection sync, M5-T10 DRC panel, M5-T11 Cross-sheet wiring, M5-T12 Autosave & recovery, M5-T13 UI contribution interfaces done 2026-10-22 - M5 complete**); next: M6 Tables and outputs.
File format: `Dcad.IO.Project` (`ProjectFormat`, `ProjectStorage`, `LibraryStore`); golden files (`samples/`, `library/`)
change only with `DCAD_UPDATE_GOLDEN=1 dotnet test ...`.
All model invariants live in `DocumentValidator`; new commands derive from `DocumentCommand` and only implement the change.
Engine: `Dcad.Engine.Connectivity.NetBuilder`, `Dcad.Engine.DerivedModel` (cached per snapshot),
`Dcad.Engine.Numbering.WireNumberer`, `Dcad.Engine.CrossReferences.CrossReferenceBuilder`. DRC framework in
`Dcad.Sdk.Drc`; basic rules in `Dcad.Plugins.DrcBasic`. See open-questions.md (D6) for a net-builder perf
budget deviation that was measured and documented rather than silently accepted.
Canvas (`Dcad.Canvas`, no Avalonia/App dependency): `Viewport`, `SpatialIndex<T>` (R-tree),
`Rendering.SceneBuilder`/`Scene`/`RenderItem`/`DefaultSymbolGenerator`/`Renderer`/`PdfExporter`,
`Interaction.InteractionState`/`SnapEngine`, `Tools.ITool` (`SelectTool`, `PlaceSymbolTool`, `WireTool`,
`MoveTool`). Sdk canvas contributions (`Dcad.Sdk.Canvas`): `IToolContribution`, `IRenderItemProvider`,
built-in tool contributions — `Dcad.Canvas` grants no `InternalsVisibleTo` access, so these use only its
public API, same as a plugin would.
App shell (`Dcad.App`, M5-T2): `Docking.DcadDockFactory` builds the dock layout (project tree, document
tabs, properties, command line, messages — panels addressable by id via `GetPane`, since `HideDockable`/
`RestoreDockable`'s string-id overloads go through `Factory.DockableLocator`, which this factory does not
populate). `ViewModels.MainWindowViewModel` owns panel visibility, theme (`Settings.AppTheme`, applied live
via `Application.RequestedThemeVariant`) and language (`Settings.AppSettings.Language`, applied at the next
start from `App.axaml.cs`) and status-bar toggles (grid/snap/ortho placeholders, not yet wired to the
canvas), all persisted through `Settings.AppSettingsStore` (JSON under the OS app-data folder, atomic
write via temp file + rename). UI strings are in `Localization.Strings` over `Resources/Strings.resx`
(en) + `Strings.vi.resx` (vi satellite). `CultureInfo.CurrentCulture` is pinned to Invariant (numeric
parsing), independent of `CurrentUICulture` (the UI language).
`ViewModels.ProjectSessionViewModel` (M5-T3) wraps a `Dcad.Core.Commands.DocumentStore` per open
project: New/Open/Save/Save As via `Services.IProjectDialogService` (real impl:
`AvaloniaProjectDialogService`, folder pickers + `Views.ConfirmDialog` for the unsaved-changes
Save/Discard/Cancel prompt); dirty tracking by comparing `ProjectDocument` structural equality against
the last-saved snapshot; recent projects persisted the same way as shell settings (loaded via
load-then-`with`, never a fresh record, or it wipes whatever the other view model just wrote to the
same file). Saving runs `ProjectStorage.Save` on a background thread (immutable snapshot; ~0.6 s for
a 2k-device project, mostly the durable full backup), queued so writes never overlap; the saved
snapshot becomes the baseline (edits made meanwhile stay dirty) inside the write task itself, and
`ResolveUnsavedChangesAsync` awaits a running save before close/New/Open. `IsSaving` drives the
status bar. `ViewModels.CommandLineViewModel` (M5-T4) resolves typed text against a
`Commands.CommandRegistry` seeded from docs/07-ui-ux.md section 4's command/alias table
(`Commands.CadCommands`); UNDO/REDO are real (routed through `ProjectSessionViewModel`), the
schematic-editing commands (WIRE, PLACEDEVICE, MOVE, ...) register their name/aliases but report "not
available yet" until M5-T6/T7 give them a canvas and an open sheet to act on. A command that prompts
(`Dcad.Sdk.Ui.ICommandSession`, `Start(arguments)` / `HandleInput`) keeps subsequent typed input routed to
itself instead of re-resolving it as a new command; every step runs behind one fault barrier (a throwing command
is reported as failed and ended, never crashes the app).
Same `Invoke(name)` entry point for the typed command line and any menu/toolbar item
(`Views.CommandPaneView` is the Command pane's real content, replacing the M5-T2 placeholder).
Typing `TOKEN args` (e.g. `M 10,20`) forwards `args` straight into the new session; an empty Enter
forwards to an active session (accept a default/finish) or, when idle, repeats the last submitted
command; Up/Down recall prior submissions; `CommandRegistry.Register` rejects (not silently
overwrites) a name/alias already claimed by another descriptor.
`DeviceGridViewModel`/`DeviceRowViewModel` (M5-T5; since U2.5 in `Dcad.Modules.Schematic.Devices`, document kind
`schematic.devices`, one view model per open tab over `IUiHost`) are the device manager grid, a "Devices" document
tab beside Welcome: a thin adapter (ADR 0008) over `ProDataGrid` (added to
`Directory.Packages.props`/`Dcad.App.csproj` this task; same `Avalonia.Controls.DataGrid`/
`DataGridTextColumn` API as the deprecated Avalonia DataGrid it forks, confirmed by reflecting the
package, so ordinary `DataGrid` XAML works unchanged). Every cell edit (Tag/Description/Part/
Location/Parent) becomes an `UpdateDevice` command on the session's `DocumentStore`, so undo/redo is
free; Parent is edited by the parent device's tag text, resolved to a `DeviceId` with a self-parent
and unknown-tag check before the command runs (the cycle/missing-parent case itself is still caught by
`DocumentValidator`). Clipboard paste (`DeviceGridView`'s own Ctrl+V handler, not ProDataGrid's
built-in clipboard pipeline - kept thin/testable per ADR 0008; clipboard read errors are caught and
shown, never thrown out of the `async void` handler) parses TSV, validates every cell first, and then
runs all changed devices as ONE `Dcad.Core.Commands.Transaction` (one undo step, all or nothing - any
invalid cell or invariant violation applies nothing and is shown in `LastError`). A blank or
whitespace-only Tag/Part cell is skipped (no "set to empty" for a required field); a blank
Description/Location/Parent cell clears it. Column logic (`ApplyTag`/`ApplyPart`/...) is shared by
single-cell edits and paste. `Refresh()` reconciles `Rows` in place by `DeviceId` (update/move/insert/
remove, never rebuild), so the grid keeps its selection across edits, and caches a tag-to-id lookup
for the Parent column. docs/open-questions.md's V4 (10k-row
perf, sort, filter) is only partly verified: inline edit/paste/undo are covered by
`DeviceGridViewModelTests`, but a large-row perf benchmark and column filtering were not built in this
task and remain open.
New device (M5-T6): `Parts.BundledLibrary` loads the repo's `library/` (copied next to the executable
by Dcad.App.csproj) into an `InMemoryPartCatalog`, which `ProjectSessionViewModel.Library` passes to
every `CommandContext` - so `AddDevice`/`UpdateDevice` embed library parts into the project
(`PartResolver` checks `LocalParts` first; there are no built-in parts, ADR 0023 §3). User/company library
sources are M9-T5, not here. (Since CR-12 the New device dialog is the Schematic module's and its part is chosen in the Part selection dialog,
DL-10; the old `PartPickerViewModel` is gone.) A temporary device is a device with no part, made
of its functions (ADR 0023 §3, docs/04-domain-model.md section 6). `Dcad.Modules.Schematic.Devices.NewDeviceViewModel` pre-fills the tag
from `Dcad.Modules.Schematic.Devices.DeviceTagSuggester` (IEC 81346 prefix by category + next free number; a user-typed tag
is never overwritten), offers the project's `Locations`, and runs one `AddDevice` (harness connectors
per port). Opened by Insert ▸ New device (SR-INS-02) and the module's `NEWDEVICE`/`ND` command (`SchematicPages.NewDeviceAsync`,
`Devices.NewDeviceDialog` through `IUiHost.ShowDialogAsync`).
Schematic editing (M5-T7; since U2.5 the Schematic module's): `Dcad.Modules.Schematic.Pages.SheetEditorViewModel`
(one per open page tab, `Pages.SheetView`) wraps the Canvas tools over the open `DocumentStore` - each tool command is
one undo step, rejected commands are reported on the command line, never thrown. Pages are the document kind
`schematic.page` (`Pages.PageDocumentKind`, key = sheet id, the first page opens with the project); `Pages.SchematicPages`
(one per host, attached through `IHostAttachable`) keeps the editors of the open page tabs, the active page, the
pending off-sheet wire, NEWSHEET / NEXTPAGE / PREVPAGE, reveal and the pin picker; `Pages.PageCommands` are the drawing
commands (scope schematic, ZOOM global); `Pages.PageContextMenu` the right-click menu (SH-28). The App's own commands
(`Commands.CadCommands` over `IShellCommands`) are UNDO, REDO, DRC and PROPERTIES;
the Schematic module's Project tab (`Navigation.ProjectTab`, an `INavigationTabContribution` the workspace lists; `ProjectTabViewModel`/`ProjectTabView`, over `IUiHost`) lists sheets (double-click opens) and devices (double-click places). Commands: SELECT, WIRE, OFFSHEET/O (ends the drawn wire off-sheet at
the pointer, other end typed as TAG.PORT.PIN), PD (`PD K1 coil` picks a symbol), MOVE, ROTATE, MIRROR
(`Core.Commands.Sheets.MirrorSymbols`), DELETE (asks whether to delete the devices too), SPLICE/SP
(`Pages.InsertSpliceTool`: splits a wire drawn once on this sheet, one `Transaction`), LABEL, TEXT, ZOOM E;
COPY/RENUMBER/DRC still report "not available yet". A wire landing on a pin that already has one asks
[S]plice/[A]llow/[C]ancel through `CommandLineViewModel.Ask`. New wires take `Pages.WireDefaults` (next
free number, part-recommended CSA else the last used). Status bar: GRID(F7) = grid snap, SNAP(F3) = object
snap, ORTHO(F8) = constrain moves/vertices; wires are always orthogonally auto-routed. `HeadlampScenarioTests`
rebuilds samples/headlamp.dcad's devices, 14 wires and nets through the view models only.
Selection (M5-T9): `Selection.SelectionModel` (owned by `MainWindowViewModel.Selection`) holds a
`SelectionSet` by entity id (devices, wires, canvas symbols, sheet). Each view publishes with itself as the
origin and mirrors every other origin's change (never its own, so no feedback): a canvas highlights every
symbol of a selected device and every selected wire drawn on it; the Devices grid selects rows
(`DeviceGridView` code-behind moves rows only); the Project panel shows a single device or sheet. The
selection follows the open store (`SelectionModel.Attach`): pruned there on every document change and
cleared when the project changes; a canvas dropping deleted owners from its own selection does NOT
republish (that would overwrite another view's selection). Device grid tag edits/pastes run
`RenameDeviceTag` (connector tags follow), like the Properties panel; Properties CSA/color edits update
`WireDefaults`' last-used values; DELETE also removes selected labels and texts.
Properties (M5-T8; since CR-12 the shell's `ViewModels.PropertiesViewModel` is only the frame and the sections come from
`IPropertySectionContribution`s - the Schematic module's builder makes one section per selected kind
(device, symbol, wire; sheet only when nothing else is selected) of `PropertyField`s (text or
choice)). Multi-select shows a common value or "(varies)" (a mixed field left empty changes nothing);
every edit is ONE `Transaction` over all selected entities (one undo step); invalid values/rejected
commands show `Error` and the fields re-read the document. Tag edits use `RenameDeviceTag` (single
device only), wire number is single-wire only.
DRC panel (M5-T10): `ViewModels.DrcPanelViewModel` in the Messages / DRC pane (`Views.DrcPaneView`) runs
`DrcRunner` with `BasicDrcRules.All` (plugin-contributed rules arrive with the plugin host, M9) on the
open document, lists issues errors first, and marks the results `IsStale` on any document change (DRC
results are derived, never stored). Clicking an issue (`Show`) turns its subject strings
(`device:{id}[:pin:..|:io:..]`, `wire:{id}`, `part:{id}`; networks have no drawing) into the shared
selection and calls `IUiHost.RevealSelection` (the page kind's `SchematicPages.Reveal`: the named page, the active
page, else the lowest-numbered page drawing any of it, then `SheetEditorViewModel.ZoomToSelection`). The `DRC`
command runs the same thing via `IShellCommands.RunDrc` and reports the summary.
Cross-sheet wiring (M5-T11): `OFFSHEET`/`O` while drawing a wire: Enter = pending (`WireTool.BreakOffSheet`
-> `Canvas.Tools.PendingOffSheetWire`, held by `SchematicPages.PendingWire`, nothing committed); the
next OTHER page activated (tab, Ctrl+PgDn/PgUp = the shell's next / previous document of the active kind) gets
`ContinueOffSheetWireTool`: optional click = its arrow, pin click = one Transaction (wire + drawing on
each sheet); Esc/another tool cancels (`SheetEditorViewModel.PendingWireEnded`). `L` = searchable pin
list (`Pages.PinPickerViewModel` / `Pages.PinPickerDialog` through `IUiHost.ShowDialogAsync`), `TAG.PORT.PIN` = typed.
Cross-sheet wires get no second-wire splice prompt (allowed; DRC CONN002 warns). Cross-references are
drawn: `SceneBuilder.Build(..., crossReferences:)` adds `CrossReferenceRenderItem` ("sheet.zone") past each
off-sheet arrow and under each symbol of a multi-symbol device; the page editor passes
`Pages.CrossReferenceCache` (per snapshot, no nets). A lone off-sheet break targets where the far pin
is drawn on another sheet (Engine `CrossReferenceBuilder`). Ground points (`Pages.GroundPlacement`):
placing one that already has a symbol adds one more place (a function of its own, one point) drawn by
the new symbol, one Transaction.
Autosave & recovery (M5-T12): `Dcad.IO.Project.AutosaveStore` writes the full project file set to
`.autosave/<UTC timestamp>/` + an `autosave.json` marker written LAST (a snapshot without it is never
offered), keeps only the newest, never touches the project's own files. `ProjectSessionViewModel`:
timer every `AppSettings.AutosaveMinutes` (default 5, 0 = off; `TimeProvider.CreateTimer`, posted to the
UI context) -> `AutosaveAsync` (only dirty + changed states, queued with saves); a successful save, a
Discard, or leaving a clean project deletes the autosave; `RecoverAfterCrashAsync` (from
`MainWindow.Opened`) and opening a project with an autosave ask Recover/Discard/Later
(`IProjectDialogService.ConfirmRecoveryAsync`, default Later; `Views.RecoveryDialog`); Recover opens the
autosaved state as unsaved changes. `AppSettings.UndoLimit` (default 200) sizes each `DocumentStore`
(no settings page yet - M5-T13 `ISettingsPage`). `AutosaveRecoveryTests` kills a real child process
(the test exe re-run with xUnit's own `-method` filter) after it autosaved, then recovers.
Plugins & UI contributions (M5-T13): `Dcad.Sdk.Plugins` (`IDcadPlugin`, `IPluginRegistry`,
`PluginRegistry.Build` - stage-1 static registration, duplicate ids throw) and `Dcad.Sdk.Ui`
(`IUiHost`/`IUiSelection`, `ICommandContribution`, `IPanelContribution`,
`ISettingsPage`, `IPropertyEditorContribution`; content is `object` - an Avalonia control in the app; the
Sdk stays Avalonia-free). `MainWindowViewModel(..., plugins:)` builds the registry from
`Plugins.BuiltInUiPlugin` (General settings page = autosave minutes + undo limit),
`Dcad.Modules.Schematic.SchematicModule` (U2.5, ADR 0016: the `schematic` workspace, the drawing commands and the
document kinds `schematic.page` (per sheet), `schematic.devices` (open on start) and `schematic.wires`, one view model per open tab; the shell tells tab content
or its data context when it is shown or hidden through `IVisibilityAware`), `BasicDrcPlugin`
(DrcBasic; the DRC panel runs `Plugins.DrcRules`) and the given plugins. Every document tab is an `IDocumentKind`
(U2.5 e3: `IViewContribution` is gone; a plugin's own document has `Workspace = "*"` and no workspace lists it) and
opens via `OpenView(id, key)` (dock ids `View:<id>`), View > Views and Tools menus list contributions, panels become a
left-column tab (Left / Right) or an Output tab (Bottom) by their `Placement` (id `Panel:<id>`, SH-26), contributed commands go through
`CommandLineViewModel.RegisterContributions` (`ICommandContribution.CreateSession`: by default the
`PromptedCommandSession` = optional `Prompt` then `Execute`; a multi-step command returns its own session;
`IUiHost.ActiveCommand`/`ActiveCommandChanged` say which command waits for input, `IUiHost.Ask` asks on a
command's behalf - WIRE's second-wire question; `IUiHost.ActiveDocument` (`DocumentRef(Kind, Key)`, the last document
tab activated, null for Welcome; the shell's `ActiveSheet` follows it, so a table tab leaves no active sheet),
`CloseView`, `DrawingModes` (grid/snap/ortho from the status bar); a tab's title follows its content's or data
context's `IDocumentTitle`; every host event is raised per handler behind a fault barrier;
`IUiSelection.SelectEntities(SelectionTarget, origin)` selects devices, wires, symbols and a page - ids the project
lacks are dropped - and `IUiHost.RevealSelection()` shows it on a page; the DRC panel uses only these;
`IUiHost.RunCommand`, `ShowDialogAsync` (shell's `Services.IDialogService`), `DocumentClosed`; a per-item document
kind's tab title comes from `IDocumentKind.ListDocuments` and the status-bar field from `StatusText`, both re-read on
every document change; NEXTPAGE / PREVPAGE are typed commands behind Ctrl+PgDn / PgUp),
property editors appear under the Properties sections, File ▸ Settings (SH-21, `SettingsDialogViewModel`) lists every
page on the left with Reset this page / Reset all (`ISettingsPage.CanReset` / `Reset`), each page created when shown, behind
the fault barrier; `AppSettingsStore.Load` keeps every good key when one is bad, null or out of range; resizable dialogs reopen at their
last size and position (`Services.DialogPlacement`, `AppSettings.Dialogs`, SH-20). The ribbon (U2.5) is built
from `IRibbonContribution`s: the Schematic module's `Ribbon.SchematicRibbon` (generated layout + item → typed command /
state bindings) and the shell's `Ribbon.ShellRibbon` (View groups, Help tab); `RibbonValidation` runs at start-up and
reports, never throws; `ICommandContribution.IsTransparent` commands (NEXTPAGE / PREVPAGE) run beside a waiting one.
`SamplePluginTests` is the done-when: a test-only plugin adds a view, panel, command, page, editor.
Canvas view (U3.1): `Rendering.DrawingStyle` is the one style table (light, dark; print always light); `RenderOptions` carries it with the
grid step and level-of-detail thresholds (`Print` has none); `DrawingFonts` is the embedded Inter (OFL, the one font exception, docs/08). The ZOOM
options P/E/S/W/1/I/O run beside a waiting command; a page's view reaches the settings through `IDocumentKind.ViewStateOf` / `RestoreViewState`.
Symbols (U3.2, ADR 0018, ADR 0023): a part's kind is its product group (`Part.Group`). A `LibrarySymbol` (`symbols/<namespace>/<id>.json`) draws one function type and knows nothing about parts;
a part function's `Points` map the block's points to part pins, and `SymbolResolver.Find` turns a function into a `SymbolDef`, so draw a function through it. Used symbols are embedded with their parts (`ProjectDocument.LocalSymbols`).
Before the first release the format changes in place at version 1, with no migrator (CR-04).
Placing: `PlaceSymbolTool` holds a ghost (`InteractionState.Ghost`), with Space/R, M and Tab through `CadCanvasControl.ToolKey`; `SheetEditorViewModel.UsePlaceDevice` / `UsePlacePart` arm it (a part makes a new device per click).
The Parts tab is `Navigation.PartsTab`; the Tool tab comes from `IUiHost.ShowToolOptions`. A symbol's texts are `SymbolTextRenderItem`s; their offsets and second line live in its Ext (`SymbolTexts`).
Selecting (U3.3): one identity, `EntityRef(Kind, Id, Sub)` (`EntityKind` constants, text form = DRC subject); the shared `SelectionSet` is a set of them with typed views. `SelectTool` selects (Shift adds, Ctrl toggles) and drags with `InteractionState.Moving`; `SheetMove.Targets` says what a move changes. One step: `MoveSheetItems`; nudges join it through `DocumentStore.ExecuteMerged`.
Wires (U3.4, ADR 0017): a `WireGraphic` is Auto, with its path computed by `Dcad.Canvas.Routing.WireRouter` (rules in docs/ui/schematic/items/routing.md), or Manual, with stored vertices; read a wire's path from `WireRenderItem.Points`, not the document. `SheetMove.Move` writes a move and what it does to wires as one step; `ManualProfile` keeps a profile or gives it up to Auto. The select tool picks a wire's grips (`WireHandles`) and draws a wire from a free pin. Module wire commands that act on nets are `Pages.WireNetEdits`.
Shortcuts (U3.4b, CR-05): a letter on a canvas runs its command at once - `ICommandContribution.Hotkey` (one letter per scope, resolved by `CommandRegistry.TryResolveHotkey` like an alias, run by `CommandLineViewModel.RunHotkey` from `MainWindow.OnWindowKeyDown`); `/` opens the command input; a command that waits for typed text owns the letters; `IUiHost.Ask(..., choiceKeys, ...)` + `CommandLineViewModel.AnswerChoice` answer a one-letter question with no Enter; `AppSettings.CadCommandTyping` (off) restores letters-open-the-input.
Deleting (CR-06): DELETE / Del deletes for real - `SheetEditorViewModel.DeleteSelection` removes symbols with the wires drawn to them and runs `DeleteDevice` for a device whose last symbol goes; the Devices and Wires tables delete selected rows with Del (`DeviceGridViewModel.DeleteSelected`, `WireListViewModel.Delete`).
Editing (U3.5): `TurnSymbols` (R, Space, M: a group about its bounding-box centre) and `AlignSymbols` (ALIGN) go through `SymbolWireFollow` for the Manual wires; `SheetClipboard` + `PasteTool` copy and paste (new devices, tags and wire numbers in one `Transaction`); `SymbolLock` (`dcad.ui.locked` in the symbol's Ext) keeps a symbol from moving; `ProjectSearch` is FIND / REPLACE; `PageContextMenu` lists the commands the selection allows.
Plan (2026-11-10, CR-08, ADR 0019): S1 (45 IEC symbols) and S2 (Symbols tab, PLACESYM = Y) are built; S2b's template parts are withdrawn by ADR 0023 §3 (P6 c4): a symbol drawn first makes a device with no part. Known open ends of built steps (unbound ribbon items, settings pages ST-02…ST-07) are listed in docs/ui/schematic/items/productivity.md (step S7).
Devices in pieces (S2c, CR-09): a placed symbol is a role of its part, a bound library symbol (`SymbolInstance.Library` + `Binding`, ADR 0021) or the generated box - always decided by `SymbolResolver.ForInstance` / `ShownPins` (what it is: `SymbolInstance.Kind` / `Role`; what is placed: `SymbolResolver.PlacedRoles`), never by reading `SymbolInstance.Function` / `Symbol` directly. `DeviceFunctions.All` is cached per snapshot; an I/O symbol is one whose block has `io` (ADR 0023 §8; a symbol's list group: `SymbolGroups`, CR-40); module messages are filled with `SchematicStrings.Format`; bound-symbol channel rows come from `Pages.SymbolChannels`. A part draws only through its functions' symbols (no inline symbols, no category defaults, ADR 0020 / 0023); Engine `Devices.DeviceFunctions` (pieces placed / free), `PartMatch` (part change by function or I/O channel, join, free channels); Core `ChangeDevicePart.RoleMap/Split/RemoveRoles`, `JoinSymbolToDevice`, `BindSymbolPins` (shared `SymbolMove`); DRC DATA006, ELEC006.
