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
    private double? _shownZoom;
    private SheetEditorViewModel? _active;
    private SheetId? _lastPage;
    private object? _shownToolOptions;
    private DocumentStore? _store; // the project the editors and the pending wire belong to

    private SchematicPages(IUiHost host)
    {
        _host = host;
        List = new PageListActions(this);
        Numbering = new NumberingActions(this);
        Navigation = new PageNavigation(this);
        Checks = new CheckActions(this);
        Dialogs = new PageDialogs(this);
        Devices = new DeviceActions(this);
        Placing = new PlacingActions(this);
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

    /// <summary>What is done to the pages of the project as a list: a new one, a copy, one less, their numbers, the next one.</summary>
    public PageListActions List { get; }

    /// <summary>Tags and wire numbers given again, and kept from it.</summary>
    public NumberingActions Numbering { get; }

    /// <summary>Going to a place on a page and back again (XR-05, XR-06): the history, the related symbols, the other end of a wire, what is selected.</summary>
    public PageNavigation Navigation { get; }

    /// <summary>The checks of the Check tab: they open a table with a filter, or select and show what they find.</summary>
    public CheckActions Checks { get; }

    /// <summary>The dialogs over a page: the properties of what is selected and of the page, plot frames, locations, colours, choosing a pin or a device.</summary>
    public PageDialogs Dialogs { get; }

    /// <summary>What is done to devices as devices: a copy, one symbol joined to another device, their parts.</summary>
    public DeviceActions Devices { get; }

    /// <summary>Putting parts, symbols, devices, channel boxes and grounds in hand: what the palette, the dialogs and the typed commands end in.</summary>
    public PlacingActions Placing { get; }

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
            var askGround = Placing.TakesGroundQuestion(editor, device);
            if (Settings.PropertiesAfterPlacing)
            {
                _host.RunCommand("PROPERTIES"); // ST-07
            }

            if (askGround)
            {
                Placing.AskGroundPoint(editor, device); // after PROPERTIES: a command run after the question would end it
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
        internal set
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

    /// <summary>I (CR-55): the search box of the palette takes the focus; Enter there puts what it found in hand.</summary>
    public void FindInPalette()
    {
        _host.ShowNavigationTab(PaletteTab.TabId);
        PaletteFocusRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? PaletteFocusRequested;

    public event Action<DesignFilter>? DesignFilterRequested;

    /// <summary>Brings the Devices navigator forward with a filter on.</summary>
    internal void FilterDesign(DesignFilter filter)
    {
        _host.ShowNavigationTab(DesignTab.TabId);
        DesignFilterRequested?.Invoke(filter);
    }

    /// <summary>The page last worked on, while another tab is in front.</summary>
    internal SheetId? LastPage => _lastPage;

    /// <summary>Whether <paramref name="editor"/> is the editor of an open page tab of the current project.</summary>
    internal bool IsOpen(SheetEditorViewModel editor) =>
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
        Navigation.Forget();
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
