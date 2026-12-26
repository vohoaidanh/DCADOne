// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// The open schematic pages of one host (SC-DOC-01): an editor per open page tab - created when the tab opens or is
/// first needed, disposed when it closes - the active page (the active document, when it is a page), the wire waiting
/// to be finished on another page (docs/07-ui-ux.md section 6, M5-T11) and the page-level actions the commands, the
/// Project tab and the shell's reveal use. Everything goes through <see cref="IUiHost"/>; one per host.
/// </summary>
public sealed class SchematicPages
{
    private static readonly ConditionalWeakTable<IUiHost, SchematicPages> ByHost = new();

    private readonly IUiHost _host;
    private readonly Dictionary<SheetId, SheetEditorViewModel> _editors = [];
    private readonly Dictionary<SheetId, string> _closedViews = [];
    private readonly Stack<NavigationLocation> _backStack = [];
    private readonly Stack<NavigationLocation> _forwardStack = [];
    private double? _shownZoom;
    private SheetEditorViewModel? _active;
    private SheetId? _lastPage;
    private object? _shownToolOptions;
    private DocumentStore? _store; // the project the editors and the pending wire belong to

    private SchematicPages(IUiHost host)
    {
        _host = host;
        Settings = new Settings.SchematicSettings(host.Settings);
        SymbolDefaults = new SymbolDefaults { Settings = Settings };
        WireDefaults.SecondWire = Settings.SecondWire;
        WireDefaults.Continuous = Settings.WireContinuous;
        WireDefaults.Changed += (_, _) =>
        {
            // The Tool tab changes them too (SC-TOOL-01): they are the ST-06 settings.
            Settings.SecondWire = WireDefaults.SecondWire;
            Settings.WireContinuous = WireDefaults.Continuous;
        };
        Settings.Changed += (_, key) => OnSettingChanged(key);
        _store = host.Store;
        if (_store is not null)
        {
            _store.DocumentChanged += OnStoreDocumentChanged;
        }

        host.ActiveDocumentChanged += (_, _) => OnActiveDocumentChanged();
        host.DocumentClosed += (_, document) => OnDocumentClosed(document);
        host.DrawingModesChanged += (_, _) => ApplyModes();
        host.StoreChanged += (_, _) => FollowStore();
        OnActiveDocumentChanged();
    }

    /// <summary>New-wire defaults shared by every page ("last used" CSA / color, docs/07-ui-ux.md section 5).</summary>
    public WireDefaults WireDefaults { get; } = new();

    /// <summary>The value and the kit choice symbol-first placing carries from one symbol to the next (SF-04, SF-06).</summary>
    public SymbolDefaults SymbolDefaults { get; }

    /// <summary>The module's settings (DP-G2, pages ST-03 … ST-07).</summary>
    public Settings.SchematicSettings Settings { get; }

    /// <summary>The last FIND, shown in the Find results tab (DP-G3).</summary>
    public FindResultsViewModel FindResults => _findResults ??= new FindResultsViewModel(_host);

    /// <summary>The host the pages belong to.</summary>
    internal IUiHost Host => _host;

    private FindResultsViewModel? _findResults;

    /// <summary>The device a click on any page placed last (SR-INS-03); it may have been deleted since.</summary>
    public DeviceId? LastPlacedDevice { get; private set; }

    /// <summary>The page the user works in: the active document when it is a page, else null (a table is active).</summary>
    public SheetEditorViewModel? Active => _active is { IsRemoved: false } active ? active : null;

    /// <summary>Another page became active, or the active page's grid changed.</summary>
    public event EventHandler? ActivePageChanged;

    /// <summary>The editors of the open page tabs.</summary>
    public IReadOnlyCollection<SheetEditorViewModel> OpenEditors => [.. _editors.Values];

    /// <summary>The wire broken off-sheet and waiting for its other pin on another page, or null.</summary>
    public PendingOffSheetWire? PendingWire { get; private set; }

    /// <summary>The pages of <paramref name="host"/>, created on first use.</summary>
    public static SchematicPages For(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return ByHost.GetValue(host, h => new SchematicPages(h));
    }

    /// <summary>The document key of a page (its sheet id).</summary>
    public static string KeyOf(SheetId sheetId) => sheetId.ToString();

    public static bool TryParseKey(string? key, out SheetId sheetId)
    {
        sheetId = default;
        if (!Guid.TryParse(key, out var id))
        {
            return false;
        }

        sheetId = new SheetId(id);
        return true;
    }

    /// <summary>Shows the page in its tab (activating it if open) and returns its editor; null when it does not exist.</summary>
    public SheetEditorViewModel? Open(SheetId sheetId)
    {
        if (_host.Store is not { } store || !store.Current.Sheets.ContainsKey(sheetId))
        {
            return null;
        }

        _host.OpenView(PageDocumentKind.KindId, KeyOf(sheetId));
        return EditorOf(sheetId);
    }

    /// <summary>The editor of a page, created when first needed (its tab opening or showing); null when the sheet does
    /// not exist in the open project.</summary>
    public SheetEditorViewModel? EditorOf(SheetId sheetId)
    {
        FollowStore();
        if (_editors.TryGetValue(sheetId, out var existing))
        {
            return existing;
        }

        if (_host.Store is not { } store || !store.Current.Sheets.ContainsKey(sheetId))
        {
            return null;
        }

        var editor = new SheetEditorViewModel(store, sheetId, WireDefaults, _host.Selection)
        {
            SymbolDefaults = SymbolDefaults,
            ShowCrossReferences = ShowCrossReferences,
            Settings = Settings,
        };
        editor.State.UnselectableKinds = UnselectableKinds(SelectionFilter);
        ApplyModes(editor, _host.DrawingModes);
        editor.GridStepChanged += (_, _) => OnActiveGridChanged(editor);
        editor.State.Changed += () => OnPageViewChanged(editor);
        editor.Message += (_, message) => _host.Report(message.Text, message.Severity);
        editor.SecondWireQuestion += (_, prompt) => _host.Ask("WIRE", prompt, ChoiceKeys(prompt), answer =>
        {
            editor.AnswerSecondWire(answer);
            return null;
        });
        editor.ItemInHand += (_, item) =>
        {
            Dcad.Sdk.Library.RecentlyUsed.For(_host.Settings).Record(item); // CR-40 d
            InHand = item;
        };
        editor.SheetRemoved += (_, _) => _host.CloseView(PageDocumentKind.KindId, KeyOf(sheetId));
        editor.PendingWireEnded += (_, completed) => EndPendingWire(completed);
        editor.OffSheetWireEnded += (_, completed) => EndOffSheetWire(completed);
        editor.DevicePlaced += (_, device) =>
        {
            LastPlacedDevice = device;
            var askGround = false;
            if (_groundToAsk is { } ask && ask.Editor == editor)
            {
                _groundToAsk = null; // the first placing on that page answers it, whatever it placed
                askGround = ask.Device == device;
            }

            if (Settings.PropertiesAfterPlacing)
            {
                _host.RunCommand("PROPERTIES"); // ST-07
            }

            if (askGround)
            {
                AskGroundPoint(editor, device); // after PROPERTIES: a command run after the question would end it
            }
        };
        editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SheetEditorViewModel.PlacementOptions) or nameof(SheetEditorViewModel.WireOptions))
            {
                ShowToolOptions();
            }
            else if (e.PropertyName == nameof(SheetEditorViewModel.ToolCommand) && ReferenceEquals(Active, editor))
            {
                if (editor.ToolCommand is not ("PLACEPART" or "PLACESYM" or "GROUND"))
                {
                    InHand = null;
                }

                ShowActiveTool();
            }
        };
        if (_closedViews.Remove(sheetId, out var view))
        {
            editor.ViewState = view;
        }

        _editors[sheetId] = editor;
        return editor;
    }

    /// <summary>CR-55: the part or symbol being placed (its <see cref="Dcad.Sdk.Library.CatalogItemKey"/>), which the palette marks; null = none.</summary>
    public string? InHand
    {
        get;
        private set
        {
            if (field != value)
            {
                field = value;
                InHandChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public event EventHandler? InHandChanged;

    /// <summary>The settings key of <see cref="ShowCrossReferences"/>.</summary>
    public const string ShowCrossReferencesKey = Dcad.Modules.Schematic.Settings.SchematicSettings.ShowCrossReferencesKey;

    private SelectionFilterKinds _selectionFilter = SelectionFilterKinds.All;

    /// <summary>SR-HOME-08: the kinds a click, a window or Select all may take on every page; kept for the session.</summary>
    public SelectionFilterKinds SelectionFilter
    {
        get => _selectionFilter;
        set
        {
            if (_selectionFilter == value)
            {
                return;
            }

            _selectionFilter = value;
            var kinds = UnselectableKinds(value);
            foreach (var editor in _editors.Values)
            {
                editor.State.UnselectableKinds = kinds;
            }

            ViewOptionsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>SR-VIEW-09: cross-reference texts drawn on every page (a setting of the module, default on; never in a PDF).</summary>
    public bool ShowCrossReferences
    {
        get => Settings.ShowCrossReferences;
        set => Settings.ShowCrossReferences = value; // OnSettingChanged applies it
    }

    /// <summary>The selection filter or the cross-reference switch changed.</summary>
    public event EventHandler? ViewOptionsChanged;

    private void OnSettingChanged(string key)
    {
        switch (key)
        {
            case Dcad.Modules.Schematic.Settings.SchematicSettings.ShowCrossReferencesKey:
                foreach (var editor in _editors.Values)
                {
                    editor.ShowCrossReferences = Settings.ShowCrossReferences;
                }

                ViewOptionsChanged?.Invoke(this, EventArgs.Empty);
                break;
            case Dcad.Modules.Schematic.Settings.SchematicSettings.SecondWireKey:
                WireDefaults.SecondWire = Settings.SecondWire;
                break;
            case Dcad.Modules.Schematic.Settings.SchematicSettings.WireContinuousKey:
                WireDefaults.Continuous = Settings.WireContinuous;
                break;
            default:
                foreach (var editor in _editors.Values)
                {
                    editor.ApplySettings();
                }

                break;
        }
    }

    private static HashSet<string> UnselectableKinds(SelectionFilterKinds filter)
    {
        var kinds = new HashSet<string>(StringComparer.Ordinal);
        void Off(SelectionFilterKinds kind, string entity)
        {
            if (!filter.HasFlag(kind))
            {
                kinds.Add(entity);
            }
        }

        Off(SelectionFilterKinds.Symbols, EntityKind.Symbol);
        Off(SelectionFilterKinds.Wires, EntityKind.Wire);
        Off(SelectionFilterKinds.Labels, EntityKind.Label);
        Off(SelectionFilterKinds.Texts, EntityKind.Text);
        Off(SelectionFilterKinds.Graphics, EntityKind.SheetGraphic);
        return kinds;
    }

    /// <summary>The internal clipboard (SE-10): the last COPY or CUT, kept for every page and project of this host.</summary>
    public SheetClipboard? Clipboard { get; set; }

    /// <summary>The one-letter answers a prompt offers: the letters in square brackets ("[S]plice / [A]llow" gives "SA").</summary>
    private static string ChoiceKeys(string prompt)
    {
        var keys = new System.Text.StringBuilder();
        for (var i = 0; i + 2 < prompt.Length; i++)
        {
            if (prompt[i] == '[' && prompt[i + 2] == ']' && char.IsAsciiLetter(prompt[i + 1]))
            {
                keys.Append(prompt[i + 1]);
            }
        }

        return keys.ToString();
    }

    /// <summary>OFFSHEET + Enter: the active page's wire waits; whichever other page is activated next continues it.
    /// False when no wire is being drawn.</summary>
    public bool BeginPendingWire()
    {
        if (Active?.BreakWireOffSheet() is not { } pending)
        {
            return false;
        }

        PendingWire = pending;
        _host.Report(SchematicStrings.PendingWireStarted);
        return true;
    }

    /// <summary>NEXTPAGE (+1) / PREVPAGE (-1): the next / previous page by number, wrapping around.</summary>
    public void Step(int offset)
    {
        if (_host.Store is not { } store || store.Current.Sheets.Count == 0)
        {
            return;
        }

        var sheets = store.Current.Sheets.Values.OrderBy(s => s.Number).ToList();
        var index = Active is { } active ? sheets.FindIndex(s => s.Id == active.SheetId) : -1;
        var next = index < 0 ? 0 : (((index + offset) % sheets.Count) + sheets.Count) % sheets.Count;
        Open(sheets[next].Id);
    }

    /// <summary>NEWSHEET: adds a page numbered after the last one, on the project's default plot frame (TB-13), and opens it.</summary>
    public void NewPage()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var number = store.Current.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1;
        var sheet = new Sheet { Id = SheetId.New(), Number = number, PlotFrameId = store.Current.Settings.DefaultPlotFrameId };
        var result = store.Execute(new AddSheet(sheet));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("NEWSHEET", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        Open(sheet.Id);
    }

    /// <summary>PG-14: Creates a Cover page and opens it.</summary>
    public void CreateCoverPage()
    {
        if (_host.Store is not { } store)
        {
            _host.Report(SchematicStrings.Said("NEWCOVER", SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
            return;
        }

        // TB-10: a cover takes the frame of the project's other cover, else dcad's cover frame - copied in with the page, one step.
        var number = store.Current.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1;
        var plotFrameId = store.Current.Sheets.Values.FirstOrDefault(s => s.Kind == SheetKind.Cover)?.PlotFrameId ?? PlotFrameDefaults.DcadA3CoverId;
        var sheet = new Sheet
        {
            Id = SheetId.New(),
            Number = number,
            Title = TitleBlockCaptions.For(store.Current.Settings.Print.Language).Text("KindCover"),
            Kind = SheetKind.Cover,
            PlotFrameId = plotFrameId,
        };

        List<IDocumentCommand> commands = [new AddSheet(sheet)];
        if (!store.Current.PlotFrames.ContainsKey(plotFrameId) && PagePlotFrames.Find(plotFrameId, store.Current, _host.Library.PlotFrames) is { } frame)
        {
            commands.Insert(0, new SetPlotFrame(frame with { SourceLibrary = null }));
        }

        var result = store.Execute(commands.Count == 1 ? commands[0] : new Transaction(commands[^1].Description, commands));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("NEWCOVER", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        Open(sheet.Id);
    }

    /// <summary>PG-15, SR-PAGE-13: a page dcad draws by itself (Contents, Device list), last in the project, opened.</summary>
    public void CreateGeneratedPage(SheetKind kind, string commandName)
    {
        if (_host.Store is not { } store)
        {
            _host.Report(SchematicStrings.Said(commandName, SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
            return;
        }

        var document = store.Current;
        var sheet = new Sheet
        {
            Id = SheetId.New(),
            Number = document.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1,
            Title = TitleBlockCaptions.For(document.Settings.Print.Language).Text("Kind" + kind), // the drawing's language: it is printed
            Kind = kind,
            PlotFrameId = document.Settings.DefaultPlotFrameId,
        };

        var result = store.Execute(new AddSheet(sheet));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said(commandName, string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        Open(sheet.Id);
    }

    /// <summary>
    /// PG-07: duplicates a page (active page by default) and opens it - its frame and drawn shapes, then everything on it pasted
    /// as a copy (new devices with the next tags, new wires with the next numbers), in one undo step. ADR 0023: a function is
    /// drawn once, so the copy draws new devices, never the originals' functions a second time.
    /// </summary>
    public void DuplicatePage(SheetId? sourceSheetId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var sourceId = sourceSheetId ?? Active?.SheetId;
        if (sourceId is null || !store.Current.Sheets.TryGetValue(sourceId.Value, out var source))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "DUPSHEET"), MessageSeverity.Warning);
            return;
        }

        var nextNumber = store.Current.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1;
        var newSheetId = SheetId.New();
        var title = string.IsNullOrEmpty(source.Title) ? null : $"{source.Title} (Copy)";
        var document = store.Current;
        var page = new Sheet
        {
            Id = newSheetId,
            Number = nextNumber,
            Title = title ?? source.Title,
            Kind = source.Kind,
            HarnessId = source.HarnessId,
            PlotFrameId = source.PlotFrameId,
            TitleBlock = source.TitleBlock,
            Ext = source.Ext,
            Graphics = ValueDictionary.FromValues(source.Graphics.Values.Select(g => g with { Id = SheetGraphicId.New() }), g => g.Id),
        };
        List<IDocumentCommand> commands = [new AddSheet(page)];
        var everything = source.Symbols.Keys.Select(EntityRef.Of).Concat(source.Labels.Keys.Select(EntityRef.Of)).Concat(source.Texts.Keys.Select(EntityRef.Of)).ToList();
        var scene = Canvas.Rendering.SceneBuilder.Build(source, document, store.Context.Parts);
        if (SheetClipboard.From(document, source, scene, everything, SheetEditorViewModel.DefaultGridStepMm) is { } copy)
        {
            commands.Add(copy.Paste(document, store.Context.Parts, newSheetId, Point2.Origin).Command);
        }

        var result = store.Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoDuplicatePage, source.Number), commands));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("DUPSHEET", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        Open(newSheetId);
    }

    /// <summary>PG-08: Deletes a page (active page by default).</summary>
    public void DeletePage(SheetId? sheetId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var targetId = sheetId ?? Active?.SheetId;
        if (targetId is null || !store.Current.Sheets.TryGetValue(targetId.Value, out var target))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "DELETEPAGE"), MessageSeverity.Warning);
            return;
        }

        if (store.Current.Sheets.Count <= 1)
        {
            _host.Report(SchematicStrings.Said("DELETEPAGE", SchematicStrings.MsgOnlyPage), MessageSeverity.Warning);
            return;
        }

        var result = store.Execute(new DeleteSheet(target.Id));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("DELETEPAGE", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        _host.CloseView(PageDocumentKind.KindId, KeyOf(target.Id));
        Step(0);
    }

    /// <summary>PG-09: Renumbers pages 1..n starting from <paramref name="start"/> with step <paramref name="step"/>.</summary>
    public void RenumberPages(int start = 1, int step = 1)
    {
        if (_host.Store is not { } store || store.Current.Sheets.Count == 0)
        {
            return;
        }

        var ordered = store.Current.Sheets.Values.OrderBy(s => s.Number).ToList();
        var dict = new Dictionary<SheetId, int>();
        for (var i = 0; i < ordered.Count; i++)
        {
            dict[ordered[i].Id] = start + i * step;
        }

        var result = store.Execute(new RenumberSheets(ValueDictionary.Create(dict)));
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Said("RENUMBERPAGES", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
        }
    }

    /// <summary>RP-07 RENUMBER (SR-WIRE-17): the Renumber wires dialog over the selected wires and the page shown.</summary>
    /// <summary>DP-08 RETAG (SR-DEV-18): the Renumber tags dialog over the selected devices, the active page or the project.</summary>
    public async Task RetagAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new Devices.RetagViewModel(store, _host.Selection.Devices, Active?.SheetId, _host.Report);
        await _host.ShowDialogAsync(new Devices.RetagDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    public async Task RenumberWiresAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new Wires.RenumberViewModel(store, _host.Library.Catalog, _host.Selection.Wires, Active?.SheetId, _host.Report);
        await _host.ShowDialogAsync(new Wires.RenumberDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>RP-07 LOCKNUMBERS (SR-WIRE-18): locks the numbers of the selected wires - or unlocks them when all are
    /// locked already - as one step; with none selected, asks whether to lock every wire's number.</summary>
    public void LockNumbers()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var document = store.Current;
        if (document.Wires.Count == 0)
        {
            _host.Report(SchematicStrings.LockNoWires, MessageSeverity.Warning);
            return;
        }

        var selected = _host.Selection.Wires.Where(document.Wires.ContainsKey).ToList();
        if (selected.Count > 0)
        {
            SetNumberLocks(store, selected, selected.Any(id => !document.Wires[id].NumberLocked));
            return;
        }

        _host.Ask("LOCKNUMBERS", SchematicStrings.Format(SchematicStrings.LockAllQuestion, document.Wires.Count), "YN", answer =>
        {
            if (answer.Trim().StartsWith('Y') || answer.Trim().StartsWith('y'))
            {
                SetNumberLocks(store, [.. store.Current.Wires.Keys], locked: true);
            }

            return null;
        });
    }

    private void SetNumberLocks(DocumentStore store, IReadOnlyList<WireId> wires, bool locked)
    {
        var commands = wires.Select(id => store.Current.Wires[id]).Where(w => w.NumberLocked != locked)
            .Select(IDocumentCommand (w) => new Core.Commands.Wires.UpdateWire(w with { NumberLocked = locked })).ToList();
        if (commands.Count > 0)
        {
            var result = store.Execute(new Transaction(locked ? $"Lock {commands.Count} wire number(s)" : $"Unlock {commands.Count} wire number(s)", commands));
            if (!result.Succeeded)
            {
                _host.Report(SchematicStrings.Said("LOCKNUMBERS", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
                return;
            }
        }

        _host.Report(SchematicStrings.Format(locked ? SchematicStrings.LockDone : SchematicStrings.UnlockDone, commands.Count), MessageSeverity.Success);
    }

    /// <summary>PG-10: Navigates to a page by number, zone reference, or description.</summary>
    public bool GoToPage(string target)
    {
        if (_host.Store is not { } store || string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        var query = target.Trim();
        // 1. Match by exact page number
        if (int.TryParse(query, System.Globalization.CultureInfo.InvariantCulture, out var number))
        {
            if (store.Current.Sheets.Values.FirstOrDefault(s => s.Number == number) is { } matchNum)
            {
                return Open(matchNum.Id) is not null;
            }
        }

        // 2. Match by page.zone (e.g. "2.3B" or "2/3B")
        var dotIdx = query.IndexOfAny(['.', '/']);
        if (dotIdx > 0 && int.TryParse(query.AsSpan(0, dotIdx), System.Globalization.CultureInfo.InvariantCulture, out var pNum))
        {
            if (store.Current.Sheets.Values.FirstOrDefault(s => s.Number == pNum) is { } matchP)
            {
                return Open(matchP.Id) is not null;
            }
        }

        // 3. Match by description/title
        var matchTitle = store.Current.Sheets.Values.FirstOrDefault(s => s.Title.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (matchTitle is not null)
        {
            return Open(matchTitle.Id) is not null;
        }

        return false;
    }

    /// <summary>XR-06: Whether there is a previous location in navigation history.</summary>
    public bool CanNavigateBack => _backStack.Count > 0;

    /// <summary>XR-06: Whether there is a forward location in navigation history.</summary>
    public bool CanNavigateForward => _forwardStack.Count > 0;

    /// <summary>XR-06: Records the active page, center, zoom, and selected entity into back history.</summary>
    public void RecordCurrentLocation()
    {
        if (Active is { } active)
        {
            var entity = active.State.Selected.Count == 1 ? (EntityRef?)active.State.Selected.First() : null;
            _backStack.Push(new NavigationLocation(active.SheetId, active.State.Viewport.Center, active.State.Viewport.Zoom, entity));
            _forwardStack.Clear();
        }
    }

    /// <summary>XR-05, XR-06: Navigates to a sheet, centering at targetPosition and selecting targetEntity.</summary>
    public bool NavigateTo(SheetId sheetId, Point2? targetPosition = null, EntityRef? targetEntity = null, bool recordHistory = true)
    {
        if (_host.Store is not { } store || !store.Current.Sheets.ContainsKey(sheetId))
        {
            return false;
        }

        // A double click's second press has started a press on the select tool already: ended here, or the view moving
        // under the still-held button reads as a drag and carries the selection to where the jump lands.
        Active?.PointerCaptureLost();
        if (recordHistory)
        {
            RecordCurrentLocation();
        }

        var editor = Open(sheetId);
        if (editor is null)
        {
            return false;
        }

        if (targetPosition is { } pos)
        {
            editor.CenterAt(pos);
        }

        if (targetEntity is { } entity)
        {
            editor.Select(entity);
        }

        return true;
    }

    /// <summary>XR-06: Navigates back to the previous location in history.</summary>
    public bool NavigateBack()
    {
        while (_backStack.Count > 0)
        {
            var target = _backStack.Pop();
            if (_host.Store?.Current.Sheets.ContainsKey(target.SheetId) == true)
            {
                if (Active is { } current)
                {
                    var entity = current.State.Selected.Count == 1 ? (EntityRef?)current.State.Selected.First() : null;
                    _forwardStack.Push(new NavigationLocation(current.SheetId, current.State.Viewport.Center, current.State.Viewport.Zoom, entity));
                }

                var editor = Open(target.SheetId);
                if (editor is not null)
                {
                    editor.CenterAt(target.Center, target.Zoom);
                    if (target.SelectedEntity is { } e)
                    {
                        editor.Select(e);
                    }

                    return true;
                }
            }
        }

        _host.Report(SchematicStrings.Said("BACK", SchematicStrings.MsgNoBack), MessageSeverity.Info);
        return false;
    }

    /// <summary>XR-06: Navigates forward to the next location in history.</summary>
    public bool NavigateForward()
    {
        while (_forwardStack.Count > 0)
        {
            var target = _forwardStack.Pop();
            if (_host.Store?.Current.Sheets.ContainsKey(target.SheetId) == true)
            {
                if (Active is { } current)
                {
                    var entity = current.State.Selected.Count == 1 ? (EntityRef?)current.State.Selected.First() : null;
                    _backStack.Push(new NavigationLocation(current.SheetId, current.State.Viewport.Center, current.State.Viewport.Zoom, entity));
                }

                var editor = Open(target.SheetId);
                if (editor is not null)
                {
                    editor.CenterAt(target.Center, target.Zoom);
                    if (target.SelectedEntity is { } e)
                    {
                        editor.Select(e);
                    }

                    return true;
                }
            }
        }

        _host.Report(SchematicStrings.Said("FORWARD", SchematicStrings.MsgNoForward), MessageSeverity.Info);
        return false;
    }

    /// <summary>SR-DEV-06: Reveal the device in the Design tab.</summary>
    public bool ShowInDesign(DeviceId? deviceId = null)
    {
        if (_host.Store is not { } store)
        {
            return false;
        }

        var targetId = deviceId;
        if (targetId is null)
        {
            if (_host.Selection.Devices.Count == 1)
            {
                targetId = _host.Selection.Devices.First();
            }
            else if (Active is { } active && active.SelectedSymbols.Count == 1 && active.Sheet is { } sheet && sheet.Symbols.TryGetValue(active.SelectedSymbols[0], out var sym))
            {
                targetId = sym.DeviceId;
            }
        }

        if (targetId is null || !store.Current.Devices.ContainsKey(targetId.Value))
        {
            _host.Report(SchematicStrings.Said("SHOWINDESIGN", SchematicStrings.MsgSelectDeviceOrSymbol), MessageSeverity.Warning);
            return false;
        }

        _host.ShowNavigationTab(Dcad.Modules.Schematic.Navigation.DesignTab.TabId);
        _host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(targetId.Value) });
        return true;
    }

    /// <summary>I (CR-55): the search box of the palette takes the focus; Enter there puts what it found in hand.</summary>
    public void FindInPalette()
    {
        _host.ShowNavigationTab(PaletteTab.TabId);
        PaletteFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? PaletteFocusRequested;

    /// <summary>XR-05, SR-DEV-07: From a coil to its contacts and back, or cycling through a device's symbols.</summary>
    public bool GoToRelated()
    {
        if (_host.Store is not { } store)
        {
            return false;
        }

        if (Active is { } active)
        {
            if (active.SelectedSymbols.Count == 1 && active.Sheet is { } sheet && sheet.Symbols.TryGetValue(active.SelectedSymbols[0], out var currentSymbol))
            {
                var allSymbols = store.Current.Sheets.Values
                    .SelectMany(s => s.Symbols.Values.Select(sym => (Sheet: s, Symbol: sym)))
                    .Where(p => p.Symbol.DeviceId == currentSymbol.DeviceId)
                    .OrderBy(p => p.Sheet.Number)
                    .ThenBy(p => p.Symbol.Position.X)
                    .ToList();

                if (allSymbols.Count <= 1)
                {
                    _host.Report(SchematicStrings.Said("GOTORELATED", SchematicStrings.MsgNoOtherSymbols), MessageSeverity.Info);
                    return false;
                }

                var currentIndex = allSymbols.FindIndex(p => p.Symbol.Id == currentSymbol.Id);
                var next = allSymbols[(currentIndex + 1) % allSymbols.Count];
                return NavigateTo(next.Sheet.Id, next.Symbol.Position, EntityRef.Of(next.Symbol.Id));
            }

            if (active.SelectedWires.Count == 1)
            {
                return GoToOtherEnd();
            }
        }

        _host.Report(SchematicStrings.Said("GOTORELATED", SchematicStrings.MsgSelectSymbolOrWire), MessageSeverity.Warning);
        return false;
    }

    /// <summary>XR-05, SR-WT-09: Jumps to the other off-sheet end of the selected wire.</summary>
    public bool GoToOtherEnd()
    {
        if (_host.Store is not { } store || Active is not { } active || active.Sheet is not { } activeSheet)
        {
            _host.Report(SchematicStrings.Said("GOTOOTHEREND", SchematicStrings.MsgSelectOffSheetWire), MessageSeverity.Warning);
            return false;
        }

        WireGraphic? activeGraphic = null;
        WireId? wireId = null;
        if (active.SelectedWireGraphics.Count == 1 && activeSheet.WireGraphics.TryGetValue(active.SelectedWireGraphics[0], out var gDirect))
        {
            activeGraphic = gDirect;
            wireId = gDirect.WireId;
        }
        else if (active.SelectedWires.Count == 1)
        {
            wireId = active.SelectedWires[0];
            activeGraphic = activeSheet.WireGraphics.Values.FirstOrDefault(g => g.WireId == wireId);
        }

        if (wireId is null || activeGraphic is null || (activeGraphic.Start is not OffSheetAnchor && activeGraphic.End is not OffSheetAnchor))
        {
            _host.Report(SchematicStrings.Said("GOTOOTHEREND", SchematicStrings.MsgSelectOffSheetWire), MessageSeverity.Warning);
            return false;
        }

        foreach (var s in store.Current.Sheets.Values.OrderBy(s => s.Number))
        {
            foreach (var g in s.WireGraphics.Values)
            {
                if (g.WireId == wireId && (s.Id != activeSheet.Id || g.Id != activeGraphic.Id) && (g.Start is OffSheetAnchor || g.End is OffSheetAnchor))
                {
                    var targetPos = g.Start is OffSheetAnchor sOff ? sOff.Position : ((OffSheetAnchor)g.End).Position;
                    return NavigateTo(s.Id, targetPos, EntityRef.Of(g.Id));
                }
            }
        }

        _host.Report(SchematicStrings.Said("GOTOOTHEREND", SchematicStrings.MsgNoCounterpart), MessageSeverity.Info);
        return false;
    }

    /// <summary>XR-07, SR-DEV-05: Shows all symbol locations for a device across sheets and jumps on selection.</summary>
    public async Task ShowAllLocationsAsync(DeviceId? deviceId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var devId = deviceId
            ?? (Active?.SelectedSymbols.Count == 1 && Active.Sheet is { } activeSheet && activeSheet.Symbols.TryGetValue(Active.SelectedSymbols[0], out var sym) ? sym.DeviceId : (DeviceId?)null)
            ?? (_host.Selection.Devices.Count == 1 ? _host.Selection.Devices.First() : (DeviceId?)null);

        if (devId is null)
        {
            _host.Report(SchematicStrings.Said("SHOWLOCATIONS", SchematicStrings.MsgSelectDeviceOrSymbol), MessageSeverity.Warning);
            return;
        }

        var viewModel = new DeviceLocationsViewModel(store, devId.Value, Active?.SheetId, Active?.SelectedSymbols.Count == 1 ? Active.SelectedSymbols[0] : null);
        var dialog = new DeviceLocationsDialog { DataContext = viewModel };
        viewModel.JumpRequested += (_, loc) =>
        {
            dialog.Close(true);
            NavigateTo(loc.SheetId, loc.Position, EntityRef.Of(loc.SymbolId));
        };

        await _host.ShowDialogAsync(dialog).ConfigureAwait(true);
    }

    public event Action<DesignFilter>? DesignFilterRequested;

    /// <summary>SR-DEV-04: Duplicates the selected device (same part, not placed).</summary>
    public bool DuplicateDevice(DeviceId? deviceId = null)
    {
        if (_host.Store is not { } store)
        {
            return false;
        }

        var targetId = deviceId;
        if (targetId is null)
        {
            if (_host.Selection.Devices.Count == 1)
            {
                targetId = _host.Selection.Devices.First();
            }
            else if (Active is { } active && active.SelectedSymbols.Count == 1 && active.Sheet is { } sheet && sheet.Symbols.TryGetValue(active.SelectedSymbols[0], out var sym))
            {
                targetId = sym.DeviceId;
            }
        }

        if (targetId is null || !store.Current.Devices.TryGetValue(targetId.Value, out var source))
        {
            _host.Report(SchematicStrings.Said("DUPLICATEDEVICE", SchematicStrings.MsgSelectDeviceOrSymbol), MessageSeverity.Warning);
            return false;
        }

        var doc = store.Current;
        var catalog = store.Context.Parts;
        var existingTags = doc.Devices.Values.Select(d => d.Tag);
        var nextTag = DeviceParts.TryBody(doc, catalog, source, out var part)
            ? DeviceTagSuggester.Suggest(catalog, part, existingTags)
            : DeviceTagSuggester.Suggest(catalog, ProductGroupId.Generic, existingTags);
        var newDev = DeviceParts.NewLike(source, DeviceId.New(), nextTag);

        if (store.Execute(new AddDevice(newDev)) is { Succeeded: false } rejected)
        {
            _host.Report(string.Join("; ", rejected.Errors.Select(e => e.Message)), MessageSeverity.Error);
            return false;
        }

        _host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(newDev.Id) });
        _host.Report(SchematicStrings.Format(SchematicStrings.DuplicateDeviceDone, nextTag), MessageSeverity.Info);
        return true;
    }

    /// <summary>SR-CHECK-02: Enable / disable rules and view active rules.</summary>
    public void ShowRules()
    {
        _host.RunCommand("DRC");
        _host.Report(SchematicStrings.Said("DRCRULES", SchematicStrings.MsgDrcRules), MessageSeverity.Info);
    }

    /// <summary>SR-CHECK-04: Filter the Design tab to devices with open pins.</summary>
    public void FilterOpenPins()
    {
        _host.ShowNavigationTab(DesignTab.TabId);
        DesignFilterRequested?.Invoke(DesignFilter.OpenPins);
    }

    /// <summary>SR-CHECK-05: Filter the Design tab to devices with no symbol.</summary>
    public void FilterUnplaced()
    {
        _host.ShowNavigationTab(DesignTab.TabId);
        DesignFilterRequested?.Invoke(DesignFilter.NotPlaced);
    }

    /// <summary>SR-CHECK-11 (SF-07): selects every device that has no part yet (drawn symbol first, or temporary).</summary>
    public void SelectGenericParts()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var document = store.Current;
        var generic = document.Devices.Values
            .Where(DeviceParts.LacksPart)
            .Select(d => d.Id)
            .ToImmutableHashSet();
        if (generic.IsEmpty)
        {
            _host.Report(SchematicStrings.GenericPartsNone, MessageSeverity.Info);
            return;
        }

        _host.Selection.SelectEntities(new SelectionTarget { Devices = generic });
        _host.Report(SchematicStrings.Format(SchematicStrings.GenericPartsSelected, generic.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)), MessageSeverity.Info);
    }

    /// <summary>SR-CHECK-06: Finds dangling off-sheet arrows whose other end is not drawn.</summary>
    public void FindDanglingOffSheet()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var doc = store.Current;
        var catalog = store.Context.Parts;
        var xrefs = CrossReferenceCache.For(doc, catalog);

        var dangling = new List<(SheetId SheetId, WireGraphic Graphic, Point2 Position)>();
        foreach (var xref in xrefs.OffSheetReferences)
        {
            if (xref.Target is null)
            {
                if (doc.Sheets.TryGetValue(xref.Sheet, out var sheet) &&
                    sheet.WireGraphics.TryGetValue(xref.Graphic, out var g))
                {
                    var pos = (xref.AtStart ? g.Start : g.End) is OffSheetAnchor off ? off.Position : default;
                    dangling.Add((sheet.Id, g, pos));
                }
            }
        }

        if (dangling.Count == 0)
        {
            _host.Report(SchematicStrings.Said("DANGLING", SchematicStrings.MsgNoDangling), MessageSeverity.Info);
            return;
        }

        _host.Report(SchematicStrings.Said("DANGLING", SchematicStrings.MsgDanglingFound, dangling.Count), MessageSeverity.Warning);
        var first = dangling[0];
        NavigateTo(first.SheetId, first.Position, EntityRef.Of(first.Graphic.Id));
    }

    /// <summary>DL-01, SR-DEV-01: Shows the device properties dialog.</summary>
    public async Task ShowDevicePropertiesAsync(DeviceId? deviceId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var targetId = deviceId;
        if (targetId is null)
        {
            if (_host.Selection.Devices.Count == 1)
            {
                targetId = _host.Selection.Devices.First();
            }
            else if (Active is { } active && active.SelectedSymbols.Count == 1 && active.Sheet is { } sheet && sheet.Symbols.TryGetValue(active.SelectedSymbols[0], out var sym))
            {
                targetId = sym.DeviceId;
            }
        }

        if (targetId is null || !store.Current.Devices.ContainsKey(targetId.Value))
        {
            _host.Report(SchematicStrings.Said("DEVICEPROPERTIES", SchematicStrings.MsgSelectDeviceOrSymbol), MessageSeverity.Warning);
            return;
        }

        // D-109: the shell's Properties dialog - the device, and the symbol it was opened from (its texts, its place).
        var items = new List<EntityRef> { EntityRef.Of(targetId.Value) };
        if (deviceId is null && Active is { } shown && shown.SelectedSymbols.Count == 1)
        {
            items.Add(EntityRef.Of(shown.SelectedSymbols[0]));
        }

        await _host.ShowPropertiesAsync(items).ConfigureAwait(true);
    }

    /// <summary>DL-03, SC-CTX-03: Shows the wire properties dialog.</summary>
    public async Task ShowWirePropertiesAsync(WireId? wireId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var targetId = wireId;
        if (targetId is null && Active is { } active && active.SelectedWires.Count == 1)
        {
            targetId = active.SelectedWires[0];
        }

        if (targetId is null || !store.Current.Wires.ContainsKey(targetId.Value))
        {
            _host.Report(SchematicStrings.Said("WIREPROPERTIES", SchematicStrings.MsgSelectOneWireFirst), MessageSeverity.Warning);
            return;
        }

        await _host.ShowPropertiesAsync([EntityRef.Of(targetId.Value)]).ConfigureAwait(true); // D-109
    }

    /// <summary>PG-04, SR-PAGE-08: Shows the page properties dialog for the active or given page.</summary>
    public async Task ShowPagePropertiesAsync(SheetId? sheetId = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var targetId = sheetId ?? Active?.SheetId;
        if (targetId is null || !store.Current.Sheets.ContainsKey(targetId.Value))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "PAGEPROPERTIES"), MessageSeverity.Warning);
            return;
        }

        var viewModel = new PagePropertiesViewModel(store, targetId.Value, _host.Library.PlotFrames);
        var frameBefore = store.Current.Sheets[targetId.Value].PlotFrameId;
        await _host.ShowDialogAsync(new PagePropertiesDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (Active is { } page && page.SheetId == targetId && store.Current.Sheets.TryGetValue(targetId.Value, out var after) && after.PlotFrameId != frameBefore)
        {
            page.ZoomToPage(); // the new paper is shown whole
        }
    }

    /// <summary>CR-46: *Apply to pages…* for the page selected (its properties are shown), else the active one.</summary>
    public async Task ShowApplyPageValuesAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        if ((_host.Selection.Sheet ?? Active?.SheetId) is not { } page || !store.Current.Sheets.ContainsKey(page))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "PAGEVALUES"), MessageSeverity.Warning);
            return;
        }

        await _host.ShowDialogAsync(new ApplyPageValuesDialog { DataContext = new ApplyPageValuesViewModel(store, page) }).ConfigureAwait(true);
    }

    /// <summary>CR-36 a: the *Plot frame* dialog for the active page (or, with no page open, for all pages); <paramref name="chosen"/> is
    /// the frame it starts on. An id nobody holds is reported.</summary>
    public async Task ShowPlotFrameDialogAsync(string? chosen = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var library = _host.Library.PlotFrames;
        if (!string.IsNullOrWhiteSpace(chosen) && PagePlotFrames.Find(chosen.Trim(), store.Current, library) is null)
        {
            _host.Report(SchematicStrings.Said("PLOTFRAME", SchematicStrings.PlotFrameUnknownId, chosen.Trim()), MessageSeverity.Warning);
            return;
        }

        var page = Active?.SheetId;
        var sources = _host.Library.Sources.ToDictionary(s => s.Id, s => s.Name, StringComparer.Ordinal);
        var viewModel = new PlotFrameDialogViewModel(store, library, sources, page, chosen: string.IsNullOrWhiteSpace(chosen) ? null : chosen.Trim(), titleBlocks: _host.Library.TitleBlocks);
        var frameBefore = page is { } id ? store.Current.Sheets[id].PlotFrameId : null;
        await _host.ShowDialogAsync(new PlotFrameDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (Active is { } active && active.SheetId == page && store.Current.Sheets.TryGetValue(active.SheetId, out var after) && after.PlotFrameId != frameBefore)
        {
            active.ZoomToPage(); // the new paper is shown whole
        }
    }

    /// <summary>PG-01, SR-PAGE-01: Shows the New page dialog.</summary>
    public async Task ShowNewPageDialogAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new NewPageViewModel(store, Active?.SheetId, _host.Library.PlotFrames);
        viewModel.PageCreated += (sheetId, _) => Open(sheetId);
        await _host.ShowDialogAsync(new NewPageDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>PR-02, SR-DEV-15: Shows the Project properties dialog on <paramref name="page"/>.</summary>
    public async Task ShowProjectPropertiesAsync(int page = 0)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new ProjectPropertiesViewModel(store) { Page = page };
        await _host.ShowDialogAsync(new ProjectPropertiesDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>PR-04, SR-DEV-13: Shows the Locations manager dialog.</summary>
    public async Task ShowLocationsDialogAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new LocationsViewModel(store, _host);
        await _host.ShowDialogAsync(new LocationsDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>CR-23: the location the last device made with New device took; the next one is offered it.</summary>
    public string? LastLocation { get; set; }

    /// <summary>PR-05, SR-DEV-14: Shows the Wire colours editor dialog.</summary>
    public async Task ShowWireColoursDialogAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new WireColoursViewModel(store);
        await _host.ShowDialogAsync(new WireColoursDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>
    /// MD-03: joins a placed symbol to <paramref name="target"/>'s free matching piece (one step); says why when it cannot.
    /// </summary>
    public bool JoinSymbol(SheetId sheet, SymbolInstanceId symbol, DeviceId target)
    {
        if (_host.Store is not { } store || !store.Current.Devices.TryGetValue(target, out var device))
        {
            return false;
        }

        if (JoinCommand(store.Current, store.Context.Parts, sheet, symbol, device) is not { } command)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.JoinNoFree, device.Tag), MessageSeverity.Warning);
            return false;
        }

        var result = store.Execute(command);
        if (!result.Succeeded)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.JoinFailed, string.Join(" ", result.Errors.Select(e => e.Message))), MessageSeverity.Warning);
        }

        return result.Succeeded;
    }

    /// <summary>
    /// MD-03: typing another device's tag for a symbol of <paramref name="device"/> asks to join the symbol to that device
    /// instead of failing on a duplicate tag. True when the question was asked (the rename then does not run).
    /// </summary>
    public bool AskJoinByTag(ProjectDocument document, DeviceId device, SymbolInstanceId symbol, string tag)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Devices.Values.FirstOrDefault(d => d.Id != device && string.Equals(d.Tag, tag, StringComparison.Ordinal)) is not { } target
            || document.Sheets.Values.FirstOrDefault(s => s.Symbols.TryGetValue(symbol, out var x) && x.DeviceId == device) is not { } sheet)
        {
            return false;
        }

        // ADR 0023 (same tag = same device): a symbol drawn first takes the tag of another device with no part at once - a
        // contact given a coil's tag is that relay's contact (EPLAN); one undo takes it back. A part asks first (MD-03).
        if (BothLackParts(document, sheet.Id, symbol, target))
        {
            JoinSymbol(sheet.Id, symbol, target.Id);
        }
        else
        {
            AskJoin(sheet.Id, symbol, target.Id);
        }

        return true;
    }

    /// <summary>
    /// MD-03: the step that joins a placed symbol to <paramref name="target"/>: into a free matching piece, else - with no
    /// part on either side - with its function (same tag = same device, ADR 0023); null when it cannot join.
    /// </summary>
    internal static IDocumentCommand? JoinCommand(ProjectDocument document, IPartCatalog catalog, SheetId sheet, SymbolInstanceId symbol, Device target)
    {
        if (Engine.Devices.PartMatch.ForJoin(document, catalog, sheet, symbol, target.Id) is { } match)
        {
            return new JoinSymbolToDevice(sheet, symbol, target.Id, match.Role, match.PinMap);
        }

        return BothLackParts(document, sheet, symbol, target) ? new JoinFunctionToDevice(sheet, symbol, target.Id) : null;
    }

    private static bool BothLackParts(ProjectDocument document, SheetId sheet, SymbolInstanceId symbol, Device target) =>
        DeviceParts.LacksPart(target)
        && document.Sheets.TryGetValue(sheet, out var page) && page.Symbols.TryGetValue(symbol, out var placed)
        && document.Devices.TryGetValue(placed.DeviceId, out var source) && DeviceParts.LacksPart(source);

    /// <summary>MD-03: the question asked when a symbol's device is renamed to the tag of another device.</summary>
    public void AskJoin(SheetId sheet, SymbolInstanceId symbol, DeviceId target)
    {
        if (_host.Store?.Current.Devices.TryGetValue(target, out var device) != true)
        {
            return;
        }

        var keys = SchematicStrings.JoinChoiceKeys;
        _host.Ask("JOIN", SchematicStrings.Format(SchematicStrings.JoinQuestion, device!.Tag), keys, answer =>
        {
            if (answer.Trim().StartsWith(keys[0].ToString(), StringComparison.OrdinalIgnoreCase))
            {
                JoinSymbol(sheet, symbol, target);
            }

            return null;
        });
    }

    /// <summary>SR-DEV-03: Change part for the one selected device.</summary>
    public async Task ChangePartAsync()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        if (_host.Selection.Devices.Count != 1)
        {
            _host.Report(SchematicStrings.Said("CHANGEPART", SchematicStrings.MsgSelectOneDevice), MessageSeverity.Warning);
            return;
        }

        // The command discards this task, so what goes wrong here must be said here.
        var deviceId = _host.Selection.Devices.First();
        if (!store.Current.Devices.TryGetValue(deviceId, out var device) || !DeviceParts.TryBody(store.Current, store.Context.Parts, device, out _))
        {
            _host.Report(SchematicStrings.Said("CHANGEPART", SchematicStrings.MsgPartUnknown), MessageSeverity.Warning);
            return;
        }

        // LB-11 (D-66): the part is chosen in the Part selection dialog, narrowed to the parts this device fits (SF-07,
        // MD-07); the Change part dialog then pairs the pieces and pins, and can go back for another part.
        var mapping = new ChangePartViewModel(store, deviceId, []) { ShowsList = false, CompatibleOnly = false };
        while (true)
        {
            var current = store.Current;
            var selection = new CatalogSelectionViewModel(
                SchematicStrings.Format(SchematicStrings.ChangePartChooseTitle, device.Tag),
                SchematicStrings.PartsSearch,
                SchematicStrings.ChangePartChooseNote,
                OtherParts(store),
                _host.Settings,
                _changeChoice)
            {
                NarrowLabel = SchematicStrings.PartsCompatibleOnly,
                Narrow = row => row.Key is PartId id && PartResolver.TryResolve(current, store.Context.Parts, id, out var part) && mapping.IsCompatible(part),
            };
            await ShowSelectionAsync(selection, OtherParts).ConfigureAwait(true);
            if (selection.Chosen is not PartId chosen || !PartResolver.TryResolve(store.Current, store.Context.Parts, chosen, out var newPart))
            {
                return;
            }

            mapping.SelectedPart = newPart;
            if (mapping.IsPlain)
            {
                mapping.ApplyCommand.Execute(null);
                if (mapping.Error is null)
                {
                    _host.Report(SchematicStrings.Format(SchematicStrings.PartAssigned, device.Tag, $"{newPart.Manufacturer} {newPart.Mpn}".Trim()), MessageSeverity.Success);
                    return;
                }
            }

            await _host.ShowDialogAsync(new ChangePartDialog { DataContext = mapping }).ConfigureAwait(true);
            if (!mapping.WantsAnotherPart)
            {
                return;
            }
        }

        IReadOnlyList<CatalogRow> OtherParts(DocumentStore s) =>
            [.. CatalogRows.Parts(s.Current, s.Context.Parts, _host.Library).Where(r => !(r.Key is PartId id && DeviceParts.Uses(device, id)))];
    }

    /// <summary>
    /// CR-37 b: *Assign part…* from the Devices tab. One device: Change part (its pieces and pins paired in the dialog). Several: one part
    /// chosen for all (parts of the first one's category first), each matched as Change part would, as one step; a device that would lose
    /// a drawn piece or a wired pin keeps its part and is named.
    /// </summary>
    public async Task AssignPartAsync(IReadOnlyList<DeviceId> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        if (_host.Store is not { } store || devices.Count == 0)
        {
            return;
        }

        if (devices.Count == 1)
        {
            _host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(devices[0]) });
            await ChangePartAsync().ConfigureAwait(true);
            return;
        }

        var first = store.Current.Devices.TryGetValue(devices[0], out var device)
            && DeviceParts.TryBody(store.Current, store.Context.Parts, device, out var part) ? part.Group : (ProductGroupId?)null;
        var selection = new CatalogSelectionViewModel(
            SchematicStrings.Format(SchematicStrings.AssignPartTitle, devices.Count),
            SchematicStrings.PartsSearch,
            SchematicStrings.AssignPartNote,
            CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library),
            _host.Settings,
            _changeChoice)
        {
            AcceptLabel = SchematicStrings.CatalogChoose,
            NarrowLabel = SchematicStrings.AssignPartSameKind,
            Narrow = first is not { } group ? null : row => row.Category == group.Value,
        };
        await ShowSelectionAsync(selection, s => CatalogRows.Parts(s.Current, s.Context.Parts, _host.Library)).ConfigureAwait(true);
        if (selection.Chosen is not PartId chosen || !PartResolver.TryResolve(store.Current, store.Context.Parts, chosen, out var newPart))
        {
            return;
        }

        var plan = PartAssignment.Plan(store.Current, store.Context.Parts, devices, newPart);
        if (PartAssignment.Apply(store, plan, SchematicStrings.Format(SchematicStrings.UndoAssignPart, newPart.Id)) is { } failed)
        {
            _host.Report(SchematicStrings.Said("ASSIGNPART", failed), MessageSeverity.Error);
            return;
        }

        if (plan.Changes.Count == 0 && plan.NeedChangePart.Count == 0)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.AssignPartNothing, newPart.Id), MessageSeverity.Info);
        }

        if (plan.Changes.Count > 0)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.AssignPartDone, plan.Changes.Count, newPart.Id), MessageSeverity.Success);
        }

        if (plan.NeedChangePart.Count > 0)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.AssignPartLeft, string.Join(", ", plan.NeedChangePart)), MessageSeverity.Warning);
        }
    }

    private readonly CatalogMemory _changeChoice = new();

    private readonly CatalogMemory _partChoice = new();
    private readonly CatalogMemory _symbolChoice = new();

    /// <summary>DL-10 (SR-INS-04, P): the Part selection dialog over the project and the catalog; null without a project.</summary>
    public CatalogSelectionViewModel? NewPartSelection() =>
        _host.Store is { } store
            ? new CatalogSelectionViewModel(SchematicStrings.PartDialogTitle, SchematicStrings.PartsSearch, SchematicStrings.PartDialogNote,
                CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library), _host.Settings, _partChoice)
            : null;

    /// <summary>DL-09 (SR-INS-17, Y): the Symbol selection dialog over the project and the catalog; null without a project.</summary>
    public CatalogSelectionViewModel? NewSymbolSelection() =>
        _host.Store is { } store
            ? new CatalogSelectionViewModel(SchematicStrings.SymbolDialogTitle, SchematicStrings.SymbolsSearch, SchematicStrings.SymbolDialogNote,
                CatalogRows.Symbols(store.Current, store.Context.Parts, _host.Library), _host.Settings, _symbolChoice)
            : null;

    /// <summary>
    /// NEWDEVICE (D-74): the New device dialog, with <paramref name="partText"/> (a part id) already chosen when given;
    /// its Choose part… goes to the Part selection dialog (DL-10) and back, keeping what was typed. A bad id is said,
    /// and the dialog opens without a part. What goes wrong is reported here: the caller discards the task.
    /// </summary>
    public async Task NewDeviceAsync(string? partText = null)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        try
        {
            var dialog = new NewDeviceViewModel(store, LastLocation);
            if (!string.IsNullOrWhiteSpace(partText) && !(PartId.TryParse(partText.Trim(), out var id) && dialog.Select(id)))
            {
                _host.Report(SchematicStrings.Format(SchematicStrings.UnknownLibraryId, "NEWDEVICE", partText.Trim()), MessageSeverity.Warning);
            }

            while (true)
            {
                await _host.ShowDialogAsync(new NewDeviceDialog { DataContext = dialog }).ConfigureAwait(true);
                if (dialog.CreatedDeviceId is not null)
                {
                    LastLocation = dialog.SelectedLocation?.Code; // CR-23: the next new device starts there
                }

                if (!dialog.WantsPart)
                {
                    return;
                }

                var selection = new CatalogSelectionViewModel(
                    SchematicStrings.NewDeviceChooseTitle,
                    SchematicStrings.PartsSearch,
                    SchematicStrings.NewDeviceChooseNote,
                    CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library),
                    _host.Settings,
                    _newDeviceChoice)
                {
                    AcceptLabel = SchematicStrings.CatalogChoose,
                };
                await ShowSelectionAsync(selection, s => CatalogRows.Parts(s.Current, s.Context.Parts, _host.Library)).ConfigureAwait(true);
                dialog.PartRequestAnswered(); // Cancel, or the same part again, must not send the user back here
                if (selection.Chosen is PartId chosen)
                {
                    dialog.Select(chosen);
                }
            }
        }
#pragma warning disable CA1031 // a fault barrier around two dialogs: reported on the Output line, never lost
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
#pragma warning restore CA1031
        {
            _host.Report(SchematicStrings.Said("NEWDEVICE", ex.Message), MessageSeverity.Error);
        }
    }

    private readonly CatalogMemory _newDeviceChoice = new();

    /// <summary>Shows a selection dialog whose rows are read again whenever the libraries change while it is open (LB-12).</summary>
    private async Task ShowSelectionAsync(CatalogSelectionViewModel selection, Func<DocumentStore, IReadOnlyList<CatalogRow>>? rows)
    {
        void OnLibraryChanged(object? sender, EventArgs e)
        {
            if (_host.Store is { } store)
            {
                selection.Reload(rows is null ? null : () => rows(store));
            }
        }

        _host.Library.Changed += OnLibraryChanged;
        try
        {
            await _host.ShowDialogAsync(new CatalogSelectionDialog { DataContext = selection }).ConfigureAwait(true);
        }
        finally
        {
            _host.Library.Changed -= OnLibraryChanged;
        }
    }

    /// <summary>PLACEPART (P): the Insert dialog on its Part tab (CR-37 a).</summary>
    public Task ChoosePartAsync() => InsertAsync(InsertPartTab);

    /// <summary>PLACESYM (Y): the Insert dialog on its Symbol tab (CR-37 a).</summary>
    public Task ChooseSymbolAsync() => InsertAsync(InsertSymbolTab);

    /// <summary>The Insert dialog's tab keys.</summary>
    public const string InsertPartTab = "part";

    public const string InsertSymbolTab = "symbol";

    /// <summary>
    /// CR-37 a: the Insert dialog (EPLAN's Insert Center) - a Part tab (CR-10's DL-10: each click a new device of the part) and a Symbol
    /// tab (DL-09: draw the function first, give it a part later), switched inside; it opens on <paramref name="tab"/>. A part chosen is in hand as PLACEPART puts it, a symbol as PLACESYM does.
    /// </summary>
    private async Task InsertAsync(string tab)
    {
        if (Active is null)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, tab == InsertSymbolTab ? "PLACESYM" : "PLACEPART"), MessageSeverity.Warning);
            return;
        }

        if (InsertSelection(tab) is not { } selection)
        {
            return;
        }

        await ShowSelectionAsync(selection, null).ConfigureAwait(true);
        if (selection.Chosen is PartId part)
        {
            PlacePart(part);
        }
        else if (selection.Chosen is SymbolRef symbol)
        {
            PlaceSymbol(symbol);
        }

        if (selection.Chosen is not null && selection.Rotation != Rotation.R0)
        {
            Active?.PlacementSetRotation(selection.Rotation); // CR-39: in hand as the preview showed it
        }
    }

    /// <summary>The Insert dialog's view model on <paramref name="tab"/>; null without a project.</summary>
    public CatalogSelectionViewModel? InsertSelection(string tab)
    {
        if (tab is not (InsertPartTab or InsertSymbolTab))
        {
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "Not a tab of the Insert dialog.");
        }

        if (_host.Store is not { } store)
        {
            return null;
        }

        CatalogTab[] tabs =
        [
            new(InsertPartTab, SchematicStrings.InsertTabPart, SchematicStrings.PartDialogTitle, SchematicStrings.PartsSearch, SchematicStrings.PartDialogNote,
                () => CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library), _partChoice) { Purpose = SchematicStrings.InsertPartPurpose, IsParts = true },
            new(InsertSymbolTab, SchematicStrings.InsertTabSymbol, SchematicStrings.SymbolDialogTitle, SchematicStrings.SymbolsSearch, SchematicStrings.SymbolDialogNote,
                () => CatalogRows.Symbols(store.Current, store.Context.Parts, _host.Library), _symbolChoice) { Purpose = SchematicStrings.InsertSymbolPurpose },
        ];
        return new CatalogSelectionViewModel(tabs, tab, _host.Settings) { ProjectName = store.Current.Meta.Name };
    }

    /// <summary>Placing a device from the Project tab arms PLACEDEVICE on the active page (the next click places it).</summary>
    public void PlaceDevice(DeviceId deviceId, string? role = null)
    {
        if (Active is not { } page)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "PLACEDEVICE"), MessageSeverity.Warning);
            return;
        }

        PlaceOn(page, deviceId, role);
    }

    /// <summary>
    /// A device goes in hand on <paramref name="page"/>: its piece <paramref name="role"/>, or its next one. CR-50: a controller with no
    /// piece named asks which channels to draw in a box first; false then (nothing is in hand yet).
    /// </summary>
    internal bool PlaceOn(SheetEditorViewModel page, DeviceId deviceId, string? role)
    {
        if (role is null && _host.Store is { } store && store.Current.Devices.TryGetValue(deviceId, out var device)
            && DeviceParts.TryBody(store.Current, store.Context.Parts, device, out var part) && ChannelBox.Suits(store.Current, store.Context.Parts, part))
        {
            BackgroundTask.Run(NewBoxAsync(page, part, deviceId, []));
            return false;
        }

        page.UsePlaceDevice(deviceId, role);
        return true;
    }

    /// <summary>
    /// CHANNELBOX (CR-50): the channels of the box selected are chosen again; with channels of one controller selected, they are offered
    /// for a new box they move into.
    /// </summary>
    public async Task ChannelBoxAsync()
    {
        if (Active is not { } page || _host.Store is not { } store || page.Sheet is not { } sheet)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "CHANNELBOX"), MessageSeverity.Warning);
            return;
        }

        var document = store.Current;
        if (page.SelectedBox is { } box && document.Devices.TryGetValue(box.DeviceId, out var device)
            && DeviceParts.TryBody(document, store.Context.Parts, device, out var part))
        {
            var viewModel = new Boxes.ChannelBoxViewModel(document, store.Context.Parts, sheet.Id, part, box);
            await _host.ShowDialogAsync(new Boxes.ChannelBoxDialog { DataContext = viewModel }).ConfigureAwait(true);
            if (viewModel.Result is { } result && ReferenceEquals(_host.Store, store) && IsOpen(page))
            {
                page.SetBoxFunctions(box.Id, result.Functions, result.TakenOutAlone);
            }

            return;
        }

        if (ChannelsSelected(page) is { } channels)
        {
            await NewBoxAsync(page, channels.Part, channels.Device, channels.Functions).ConfigureAwait(true);
            return;
        }

        _host.Report(SchematicStrings.Said("CHANNELBOX", SchematicStrings.BoxSelectFirst), MessageSeverity.Warning);
    }

    /// <summary>The channels of one controller that are selected on <paramref name="page"/>, each drawn alone; null for any other selection.</summary>
    internal (DeviceId Device, Part Part, IReadOnlyList<string> Functions)? ChannelsSelected(SheetEditorViewModel page)
    {
        if (_host.Store is not { } store || page.Sheet is not { } sheet)
        {
            return null;
        }

        var symbols = page.SelectedSymbols.Select(id => sheet.Symbols[id]).ToList();
        return symbols.Count > 0 && symbols.TrueForAll(s => s.Only is not null && s.DeviceId == symbols[0].DeviceId)
            && store.Current.Devices.TryGetValue(symbols[0].DeviceId, out var device)
            && DeviceParts.TryBody(store.Current, store.Context.Parts, device, out var part)
            && ChannelBox.Suits(store.Current, store.Context.Parts, part)
                ? (device.Id, part, [.. symbols.OrderByDescending(s => s.Position.Y).ThenBy(s => s.Position.X).SelectMany(s => s.Functions)])
                : null;
    }

    /// <summary>CR-50: which channels a new box draws - of <paramref name="device"/>, or (null) chosen in the dialog: a new device of the
    /// part or one that has channels left. The box then goes in hand, or the channels one by one.</summary>
    private async Task NewBoxAsync(SheetEditorViewModel page, Part part, DeviceId? device, IReadOnlyList<string> chosen)
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new Boxes.ChannelBoxViewModel(store.Current, store.Context.Parts, page.SheetId, part, device, chosen);
        if (device is { } full && viewModel.Rows.All(r => !r.CanChoose))
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.BoxNothingLeft, store.Current.Devices[full].Tag));
            return;
        }

        await _host.ShowDialogAsync(new Boxes.ChannelBoxDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (viewModel.Result is not { } result || !ReferenceEquals(_host.Store, store) || !IsOpen(page))
        {
            return;
        }

        if (!result.OneByOne)
        {
            page.UsePlaceBox(result.Device, part.Id, result.Functions);
        }
        else if (result.Device is { } existing)
        {
            page.UsePlaceDevice(existing);
        }
        else
        {
            page.UsePlacePart(part.Id);
        }
    }

    /// <summary>A chosen (or dropped) part arms PLACEDEVICE on the active page: each click places a new device.</summary>
    /// <summary>
    /// GROUND / GND (SR-INS-07, CR-29, CR-30): a ground symbol in hand at once - as EPLAN and Capital place a ground or
    /// potential symbol straight from the ribbon. Without <paramref name="tag"/> it belongs to the ground point used last,
    /// else the first one, else a new one (GND1, made by the first click); when the project had ground points, the first
    /// click then asks which one it belongs to, with them listed and a new one offered (<see cref="AskGroundPoint"/>).
    /// <c>GROUND G2</c> picks or makes another with no question. Enter repeats it.
    /// </summary>
    /// <param name="style">The ground symbol's style when one was picked (the palette); null = the project's.</param>
    public void PlaceGround(string tag, string? style = null)
    {
        if (Active is not { } page || _host.Store is not { } store)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "GROUND"), MessageSeverity.Warning);
            return;
        }

        var document = store.Current;
        var grounds = GroundPoints(document, store.Context.Parts);
        var device = tag.Length > 0
            ? grounds.FirstOrDefault(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase))
            : grounds.FirstOrDefault(d => d.Id == _lastGround) ?? grounds.FirstOrDefault();
        var name = device?.Tag ?? (tag.Length > 0 ? tag : DeviceTagSuggester.Suggest(store.Context.Parts, ProductGroupId.GroundPoint, document.Devices.Values.Select(d => d.Tag)));
        var id = device?.Id ?? DeviceId.New();
        _lastGround = id;
        _groundToAsk = tag.Length == 0 && device is not null ? (page, id) : null;
        page.UsePlaceGround(id, name, style);
        InHand = Dcad.Sdk.Library.CatalogItemKey.Of(GroundStyle.SymbolOf(style ?? document.Settings.Drawing.GroundSymbol));
        _host.Report(SchematicStrings.Said("GROUND", SchematicStrings.GroundClickToPlace, name));
        _host.RepeatWith($"GROUND {name}");
    }

    private DeviceId? _lastGround;

    // CR-30: the ground placing whose first click asks which ground point the symbol belongs to.
    private (SheetEditorViewModel Editor, DeviceId Device)? _groundToAsk;

    /// <summary>
    /// CR-30: after a ground symbol is placed: which ground point it belongs to - Enter keeps <paramref name="device"/>, the
    /// project's other ground points and a new one are listed to pick (typing a new name makes that one). Another answer
    /// places it again for that ground point, in the same undo step.
    /// </summary>
    private void AskGroundPoint(SheetEditorViewModel editor, DeviceId device)
    {
        if (_host.Store is not { } store || editor.LastPlacedSymbol is not { } placed || !store.Current.Devices.TryGetValue(device, out var current))
        {
            return;
        }

        var document = store.Current;
        var fresh = DeviceTagSuggester.Suggest(store.Context.Parts, ProductGroupId.GroundPoint, document.Devices.Values.Select(d => d.Tag));
        var values = GroundValues(document, store.Context.Parts, device).Append(new CommandValue(fresh, SchematicStrings.GroundNewPoint)).ToList();
        _host.Ask("GROUND", SchematicStrings.Format(SchematicStrings.GroundWhichPoint, current.Tag), values, answer =>
        {
            var tag = answer.Trim();
            if (tag.Length == 0 || string.Equals(tag, current.Tag, StringComparison.OrdinalIgnoreCase) || _host.Store is not { } now)
            {
                return null;
            }

            var target = GroundPoints(now.Current, now.Context.Parts).FirstOrDefault(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase));
            var id = target?.Id ?? DeviceId.New();
            if (editor.PlaceGroundAgain(placed, id, target?.Tag ?? tag))
            {
                _lastGround = id;
                _host.Report(SchematicStrings.Said("GROUND", SchematicStrings.GroundMovedTo, target?.Tag ?? tag));
            }

            return null;
        });
    }

    /// <summary>CR-30: the project's ground points to pick from - tag, then how many symbols draw it (and its description);
    /// <paramref name="inUse"/> is said to be the one in use.</summary>
    internal static IEnumerable<CommandValue> GroundValues(ProjectDocument document, IPartCatalog parts, DeviceId? inUse = null) =>
        GroundPoints(document, parts).Select(d =>
        {
            var symbols = document.Sheets.Values.Sum(s => s.Symbols.Values.Count(x => x.DeviceId == d.Id));
            var detail = SchematicStrings.Format(SchematicStrings.GroundSymbolCount, symbols);
            detail = string.IsNullOrWhiteSpace(d.Description) ? detail : $"{d.Description} · {detail}";
            return new CommandValue(d.Tag, d.Id == inUse ? $"{SchematicStrings.GroundInUse} · {detail}" : detail);
        });

    /// <summary>The ground point devices of the project, by tag.</summary>
    internal static List<Device> GroundPoints(ProjectDocument document, IPartCatalog parts) =>
        [.. document.Devices.Values
            .Where(d => ConnectionDevices.Is(d, FunctionTypes.GroundPoint))
            .OrderBy(d => d.Tag, StringComparer.OrdinalIgnoreCase)];

    public void PlacePart(PartId partId)
    {
        if (Active is not { } page)
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, "PLACEDEVICE"), MessageSeverity.Warning);
            return;
        }

        if (_host.Store is { } store && PartResolver.TryResolve(store.Current, store.Context.Parts, partId, out var part) && ChannelBox.Suits(store.Current, store.Context.Parts, part))
        {
            _host.RepeatWith($"PLACEPART {partId}");
            BackgroundTask.Run(NewBoxAsync(page, part, null, [])); // CR-50: a controller asks which channels this page draws
            return;
        }

        if (page.UsePlacePart(partId))
        {
            _host.RepeatWith($"PLACEPART {partId}"); // DP-02: Enter takes the same part in hand again
        }
    }

    /// <summary>
    /// <c>PLACEPART &lt;id&gt;</c> / <c>PLACESYM &lt;id&gt;</c>, how another module places by name (D-70: the Library Manager's
    /// Place): the page last worked on comes back to the front when another tab (the manager) is active, then the part
    /// or symbol is in hand there. Says why when the id is unknown or the project has no page.
    /// </summary>
    public void PlaceById(string command, string text, bool symbol)
    {
        if (Active is null)
        {
            var page = _lastPage is { } last && _host.Store?.Current.Sheets.ContainsKey(last) == true ? last
                : _host.Store?.Current.Sheets.Values.OrderBy(s => s.Number).Select(s => (SheetId?)s.Id).FirstOrDefault();
            if (page is { } sheet)
            {
                Open(sheet);
            }
        }

        if (symbol && SymbolRef.TryParse(text, out var symbolRef))
        {
            PlaceSymbol(symbolRef);
        }
        else if (!symbol && PartId.TryParse(text, out var partId))
        {
            PlacePart(partId);
        }
        else
        {
            _host.Report(SchematicStrings.Format(SchematicStrings.UnknownLibraryId, command, text), MessageSeverity.Warning);
        }
    }

    /// <summary>Placing a symbol arms PLACESYM on the active page: its template part, with <paramref name="value"/> or the last one placed (SF-03).</summary>
    public void PlaceSymbol(SymbolRef symbolRef, string? value = null)
    {
        if (Active is not { } page)
        {
            _host.Report(SchematicStrings.PlaceSymbolOpenPage, MessageSeverity.Warning);
            return;
        }

        // CR-55: a ground symbol belongs to a ground point of the project, wherever it was picked (GROUND).
        if (GroundStyle.All.FirstOrDefault(s => GroundStyle.SymbolOf(s) == symbolRef) is { } ground)
        {
            PlaceGround(string.Empty, ground);
            return;
        }

        if (page.UsePlaceSymbol(symbolRef, value))
        {
            _host.RepeatWith($"PLACESYM {symbolRef}"); // DP-02
        }
    }

    /// <summary>
    /// Shows the shared selection on a page (M5-T10, "click to zoom to entity"): the page the selection names if it
    /// draws any of it, else the active page if it does, else the lowest-numbered page that does, opened and zoomed to
    /// the selection; a selection that is only a page opens it. False when no page draws any of it.
    /// </summary>
    public bool Reveal()
    {
        if (_host.Store is not { } store)
        {
            return false;
        }

        var selection = _host.Selection;
        bool Shows(Sheet sheet) =>
            sheet.Symbols.Values.Any(s => selection.Devices.Contains(s.DeviceId) || selection.Symbols.Contains(s.Id))
            || sheet.WireGraphics.Values.Any(g => selection.Wires.Contains(g.WireId))
            || selection.Entities.Any(e => (e.Kind == EntityKind.Label && sheet.Labels.ContainsKey(new SignalLabelId(e.Id)))
                || (e.Kind == EntityKind.Text && sheet.Texts.ContainsKey(new TextNoteId(e.Id)))); // DP-G3: a found label or text

        var document = store.Current;
        var named = selection.Sheet is { } namedId && document.Sheets.TryGetValue(namedId, out var namedPage) ? namedPage : null;
        var target = named is not null && Shows(named)
            ? named.Id
            : Active is { Sheet: { } active } && Shows(active)
                ? active.Id
                : document.Sheets.Values.OrderBy(s => s.Number).FirstOrDefault(Shows)?.Id;
        if (target is null)
        {
            var onlyAPage = named is not null && selection.Devices.Count == 0 && selection.Wires.Count == 0 && selection.Symbols.Count == 0;
            return onlyAPage && Open(named!.Id) is not null;
        }

        Open(target.Value)?.ZoomToSelection();
        return true;
    }

    /// <summary>OFFSHEET + L: the pin list for the wire being drawn on <paramref name="target"/> (a dialog over the main
    /// window), which then ends at the chosen pin. Nothing happens when the dialog is cancelled, or when the page is no
    /// longer open in the same project once it closes - the command that asked has already ended, so the dialog must
    /// not commit onto a closed page or into another project.</summary>
    public async Task PickPinAsync(SheetEditorViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (_host.Store is not { } store)
        {
            return;
        }

        var viewModel = new PinPickerViewModel(store.Current, store.Context.Parts, target.RoutingStartPin);
        await _host.ShowDialogAsync(new PinPickerDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (viewModel.Result is { } pin && ReferenceEquals(_host.Store, store) && IsOpen(target))
        {
            target.FinishWireOffSheet(pin);
        }
    }

    /// <summary>CR-20: Place device picks its device in a list (<see cref="Devices.DevicePickerDialog"/>); the chosen one goes
    /// in hand on <paramref name="target"/>, as PD &lt;tag&gt; does. False when nothing was chosen.</summary>
    public async Task<bool> PickDeviceAsync(SheetEditorViewModel target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (_host.Store is not { } store)
        {
            return false;
        }

        var viewModel = new Devices.DevicePickerViewModel(store.Current, store.Context.Parts);
        await _host.ShowDialogAsync(new Devices.DevicePickerDialog { DataContext = viewModel }).ConfigureAwait(true);
        if (viewModel.Result is not { } device || !ReferenceEquals(_host.Store, store) || !IsOpen(target) || !store.Current.Devices.TryGetValue(device, out var chosen))
        {
            return false;
        }

        _host.RepeatWith("PLACEDEVICE " + chosen.Tag); // DP-02: Enter takes the same device again
        if (PlaceOn(target, device, null))
        {
            _host.Report(SchematicStrings.Said("PLACEDEVICE", SchematicStrings.MsgClickToPlace, chosen.Tag));
        }

        return true;
    }

    /// <summary>Whether <paramref name="editor"/> is the editor of an open page tab of the current project.</summary>
    private bool IsOpen(SheetEditorViewModel editor) =>
        !editor.IsRemoved && _editors.TryGetValue(editor.SheetId, out var open) && ReferenceEquals(open, editor);

    /// <summary>SC-TOOL-02: the Tool tab shows the active page's tool; another page or a table has none in hand. Told only
    /// when that changes: the shell brings the Tool tab forward and rebuilds its controls each time, and a null from here
    /// must not wipe what another module's document has shown.</summary>
    private void ShowToolOptions()
    {
        object? options = (object?)Active?.PlacementOptions ?? Active?.WireOptions;
        if (!ReferenceEquals(options, _shownToolOptions))
        {
            _shownToolOptions = options;
            _host.ShowToolOptions(options switch
            {
                PlaceToolOptionsViewModel place => () => new PlaceToolOptionsView { DataContext = place },
                WireToolOptionsViewModel wire => () => new WireToolOptionsView { DataContext = wire },
                _ => null,
            });
        }
    }

    private void OnActiveDocumentChanged()
    {
        var previous = _active;
        _active = _host.ActiveDocument is { Kind: PageDocumentKind.KindId } document && TryParseKey(document.Key, out var sheetId)
            ? EditorOf(sheetId)
            : null;
        _lastPage = _active?.SheetId ?? _lastPage;
        if (PendingWire is { } pending && Active is { } page && !ReferenceEquals(previous, page) && page.SheetId != pending.Sheet)
        {
            page.ContinuePendingWire(pending);
        }

        if (previous?.ActiveTool is OffSheetWireTool { IsInProgress: true } inProgress && Active is { } newPage && !ReferenceEquals(previous, newPage))
        {
            if (inProgress.CurrentStage >= OffSheetWireTool.OffSheetStage.PlaceDestArrow)
            {
                previous.State.ToolPreviews = inProgress.SourcePreviews;
                previous.State.ToolPreview = null;
            }

            newPage.UseOffSheetWire(inProgress);
        }

        if (Active is { } now)
        {
            _host.SetGridStatus(now.GridStepMm);
        }

        ShowZoom();

        ActivePageChanged?.Invoke(this, EventArgs.Empty);
        ShowToolOptions();
        ShowActiveTool();
    }

    /// <summary>CR-20: the ribbon shows the active page's tool pressed (Select is the default: none named).</summary>
    private void ShowActiveTool() =>
        _host.SetActiveTool(Active?.ToolCommand is { } command && command != "SELECT" ? command : null);

    private void OnPageViewChanged(SheetEditorViewModel editor)
    {
        if (ReferenceEquals(Active, editor))
        {
            ShowZoom();
        }
    }

    /// <summary>Told only when it changes: this follows every state change of the page, down to each pointer move.</summary>
    private void ShowZoom()
    {
        var zoom = Active?.State.Viewport.Zoom;
        if (zoom != _shownZoom)
        {
            _shownZoom = zoom;
            _host.SetZoomStatus(zoom is { } shown ? PageDocumentKind.ZoomText(shown) : null);
        }
    }

    private void OnActiveGridChanged(SheetEditorViewModel editor)
    {
        if (ReferenceEquals(Active, editor))
        {
            _host.SetGridStatus(editor.GridStepMm);
            ActivePageChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The editors and the pending wire belong to one project: once the host's project changes they are dropped. Checked
    /// whenever an editor is needed too, since the shell opens the new project's first page before the host announces
    /// the change - an old wire must not continue there, nor an editor of the old store come back for the same sheet id.
    /// </summary>
    private void FollowStore()
    {
        if (ReferenceEquals(_store, _host.Store))
        {
            return;
        }

        if (_store is not null)
        {
            _store.DocumentChanged -= OnStoreDocumentChanged;
        }

        _store = _host.Store;
        if (_store is not null)
        {
            _store.DocumentChanged += OnStoreDocumentChanged;
        }

        _closedViews.Clear();
        _backStack.Clear();
        _forwardStack.Clear();
        PendingWire = null;
        WireDefaults.NextNumber = null; // a typed number belongs to the project it was typed for

        foreach (var editor in _editors.Values)
        {
            editor.Dispose();
        }

        _editors.Clear();
        _active = null;
        ShowToolOptions(); // a reopened project can keep the same active document key, so nothing else would say so
    }

    /// <summary>A typed wire number is used once: as soon as a wire has it, numbering is automatic again - deleting that
    /// wire later (or undoing it) does not bring the typed number back for the next one. An undo / redo ends the pending
    /// wire, whose start may be what went away, whether or not a page has started continuing it yet.</summary>
    private void OnStoreDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        if (e.Kind != DocumentChangeKind.Execute)
        {
            EndPendingWire(completed: false);
        }

        if (WireDefaults.NextNumber is { } typed && e.After.Wires.Values.Any(w => string.Equals(w.Number, typed, StringComparison.Ordinal)))
        {
            WireDefaults.NextNumber = null;
        }
    }

    /// <summary>A page's view to remember across restarts (CV-14), or null if it has not been opened. Does not follow the
    /// store: the shell asks while it leaves a project, when the host already has the next one and these editors are still
    /// the ones being left.</summary>
    internal string? ViewStateOf(string? key)
    {
        return !TryParseKey(key, out var sheetId) ? null
            : _editors.TryGetValue(sheetId, out var editor) ? editor.ViewState
            : _closedViews.GetValueOrDefault(sheetId);
    }

    /// <summary>Gives a page back its remembered view, now or when its editor is created.</summary>
    internal void RestoreViewState(string? key, string state)
    {
        FollowStore();
        if (!TryParseKey(key, out var sheetId))
        {
            return;
        }

        if (_editors.TryGetValue(sheetId, out var editor))
        {
            editor.ViewState = state;
        }
        else
        {
            _closedViews[sheetId] = state;
        }
    }

    private void OnDocumentClosed(DocumentRef document)
    {
        if (document.Kind != PageDocumentKind.KindId || !TryParseKey(document.Key, out var sheetId)
            || !_editors.Remove(sheetId, out var editor))
        {
            return;
        }

        if (editor.ViewState is { } view)
        {
            _closedViews[sheetId] = view; // CV-14: while the project is open, a page keeps its view
        }

        editor.Dispose();
        if (ReferenceEquals(_active, editor))
        {
            _active = null;
        }
    }

    private void EndPendingWire(bool completed)
    {
        if (PendingWire is null)
        {
            return;
        }

        PendingWire = null;
        foreach (var editor in _editors.Values)
        {
            editor.DropPendingWire();
        }

        _host.Report(completed ? SchematicStrings.PendingWireCompleted : SchematicStrings.PendingWireCancelled);
    }

    private void EndOffSheetWire(bool completed)
    {
        foreach (var editor in _editors.Values)
        {
            editor.DropOffSheetWire();
        }
    }

    private void ApplyModes()
    {
        var modes = _host.DrawingModes;
        foreach (var editor in _editors.Values)
        {
            ApplyModes(editor, modes);
        }
    }

    private static void ApplyModes(SheetEditorViewModel editor, DrawingModes modes)
    {
        editor.ApplyModes(modes.Grid, modes.Snap, modes.Ortho);
        editor.ShowGrid = modes.ShowGrid;
        editor.ShowMarkers = modes.ShowMarkers;
    }
}
