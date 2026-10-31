// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Commands;
using Dcad.App.Docking;
using Dcad.App.Localization;
using Dcad.App.Parts;
using Dcad.App.Plugins;
using Dcad.App.Ribbon;
using Dcad.App.Selection;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;
using Dcad.Plugins.DrcBasic;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.ViewModels;

/// <summary>
/// The main window's shell state (M5-T2): dock layout, status-bar toggles, theme and language,
/// all persisted via <see cref="AppSettingsStore"/>. Language changes apply on the next restart,
/// per docs/10-implementation-plan.md's M5-T2 "done when" criterion.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject, ISchematicHost, IShellViews
{
    private const string SheetDocumentPrefix = "Sheet:";
    private const string ToolStripSeparator = "-";
    private const string GridField = "grid";
    private const string SnapField = "snap";
    private const string OrthoField = "ortho";

    // The App's schematic page, until it moves into the Schematic module as a document kind (U2.5 b3d).
    private static readonly IReadOnlyList<string> SheetToolStrip = ["SELECT", "WIRE", "PLACEDEVICE", "TEXT", ToolStripSeparator, "ZOOM E"];
    private static readonly IReadOnlyList<string> SheetStatusFields = [GridField, SnapField, OrthoField];
    private const string ViewDocumentPrefix = "View:";

    private readonly DcadDockFactory _factory;
    private readonly AppSettingsStore _settingsStore;
    private readonly INewDeviceDialogService _newDeviceDialogs;
    private readonly IPinPickerDialogService _pinPickerDialogs;
    private readonly IDialogService _dialogs;
    private PendingOffSheetWire? _pendingWire;
    private readonly Dictionary<SheetId, SheetEditorViewModel> _editors = [];
    private readonly UiHost _host;
    private readonly Dictionary<SheetId, (SheetEditorViewModel Editor, IDockable Document)> _openSheets = [];
    private readonly Dictionary<IDockable, DocumentRef> _openDocuments = [];
    private readonly Dictionary<string, IReadOnlyList<ToolStripItemViewModel>> _toolStrips = [];
    private IReadOnlyList<ToolStripItemViewModel> _toolStrip = [];
    private IReadOnlyList<string> _statusFields = [];
    private Dictionary<string, RibbonItemViewModel> _ribbonItemsByCommand = [];
    private DocumentStore? _sheetsStore;
    private bool _initializing = true;
    private string? _errorBeforeSave;

    /// <summary>The sheet tab the user last activated (M5-T7); what the command line's schematic commands act on.</summary>
    [ObservableProperty]
    private SheetEditorViewModel? _activeSheet;

    [ObservableProperty]
    private string _title = "dcad";

    /// <summary>The left column (SH-08; Ctrl+B): navigation tabs over Properties.</summary>
    [ObservableProperty]
    private bool _isProjectPaneVisible = true;

    /// <summary>The Properties part of the left column (SH-09).</summary>
    [ObservableProperty]
    private bool _isPropertiesPaneVisible = true;

    [ObservableProperty]
    private PanelTabViewModel? _selectedNavTab;

    /// <summary>"✓ Saved 10:42" in the status bar after the last successful save (SH-13); null before.</summary>
    [ObservableProperty]
    private string? _savedText;

    [ObservableProperty]
    private bool _isGridEnabled = true;

    [ObservableProperty]
    private bool _isSnapEnabled = true;

    [ObservableProperty]
    private bool _isOrthoEnabled;

    [ObservableProperty]
    private AppTheme _theme = AppTheme.System;

    [ObservableProperty]
    private string _language = "en";

    [ObservableProperty]
    private string? _languageChangeNotice;

    private static readonly System.Text.CompositeFormat ContributionFailedFormat = System.Text.CompositeFormat.Parse(Strings.ContributionFailed);

    private readonly IReadOnlyList<DocumentType> _documentTypes;

    public MainWindowViewModel()
        : this(new AppSettingsStore(), new AvaloniaProjectDialogService(), new AvaloniaNewDeviceDialogService(), BundledLibrary.Load())
    {
    }

    public MainWindowViewModel(
        AppSettingsStore settingsStore,
        IProjectDialogService? projectDialogs = null,
        INewDeviceDialogService? newDeviceDialogs = null,
        InMemoryPartCatalog? library = null,
        IPinPickerDialogService? pinPickerDialogs = null,
        IEnumerable<IDcadPlugin>? plugins = null,
        IDialogService? dialogs = null)
    {
        _dialogs = dialogs ?? new AvaloniaDialogService();
        _pinPickerDialogs = pinPickerDialogs ?? new AvaloniaPinPickerDialogService();
        _settingsStore = settingsStore;
        _newDeviceDialogs = newDeviceDialogs ?? new AvaloniaNewDeviceDialogService();
        Session = new ProjectSessionViewModel(projectDialogs ?? new AvaloniaProjectDialogService(), settingsStore, library: library);
        Session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
            {
                NewDeviceCommand.NotifyCanExecuteChanged();
                NewSheetCommand.NotifyCanExecuteChanged();
                OnProjectChanged();
            }

            if (e.PropertyName is nameof(ProjectSessionViewModel.ProjectName) or nameof(ProjectSessionViewModel.IsDirty))
            {
                UpdateTitle();
            }

            if (e.PropertyName == nameof(ProjectSessionViewModel.IsSaving))
            {
                OnSavingChanged();
            }

            if (e.PropertyName == nameof(ProjectSessionViewModel.CanUndo))
            {
                UndoCommand.NotifyCanExecuteChanged();
            }

            if (e.PropertyName == nameof(ProjectSessionViewModel.CanRedo))
            {
                RedoCommand.NotifyCanExecuteChanged();
            }
        };

        CommandLine = new CommandLineViewModel(Session, this);
        ProjectTree = new ProjectTreeViewModel(Session, id => OpenSheet(id), PlaceDeviceOnActiveSheet, Selection);

        // UI contributions (M5-T13): the app's own views and the basic DRC register like any plugin would.
        _host = new UiHost(Session, Selection, CommandLine, this);
        Plugins = PluginRegistry.Build(
        [
            new SchematicModule(),
            new BuiltInUiPlugin(id => _editors.GetValueOrDefault(id), _settingsStore),
            new BasicDrcPlugin(),
            .. plugins ?? [],
        ]);
        CommandLine.RegisterContributions(Plugins.Commands, _host);
        Properties = new PropertiesViewModel(Session, Selection, WireDefaults, Plugins.PropertyEditors, _host);
        Drc = new DrcPanelViewModel(_host, Plugins.DrcRules);
        // Shell regions (docs/ui SH-08, SH-11, SH-12, SH-16): the left column tabs, the Output panel, the toast and
        // the quick tool strip; the dock only holds the document tabs. Plugin panels become left-column tabs
        // (Left / Right placement) or Output tabs (Bottom).
        PanelTabViewModel PluginTab(Dcad.Sdk.Ui.IPanelContribution p) =>
            new(DcadDockFactory.PanelPrefix + p.Id, p.Title, "widgets", () => ContentOrError(p.Title, () => p.CreateContent(_host)));
        NavTabs =
        [
            new PanelTabViewModel("project", Strings.NavTabProject, "folder_open", ProjectTree),
            new PanelTabViewModel("design", Strings.NavTabDesign, "account_tree",
                new PlaceholderViewModel(Strings.NavTabDesign, Strings.PlaceholderLater.Replace("{0}", "U3.9", StringComparison.Ordinal))),
            new PanelTabViewModel("parts", Strings.NavTabParts, "local_library",
                new PlaceholderViewModel(Strings.NavTabParts, Strings.PlaceholderLater.Replace("{0}", "U3.2", StringComparison.Ordinal))),
            .. Plugins.Panels.Where(p => p.Placement != Dcad.Sdk.Ui.PanelPlacement.Bottom).Select(PluginTab),
        ];
        SelectedNavTab = NavTabs[0];
        Output = new OutputViewModel(CommandLine, Drc, [.. Plugins.Panels.Where(p => p.Placement == Dcad.Sdk.Ui.PanelPlacement.Bottom).Select(PluginTab)]);
        Output.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OutputViewModel.IsOpen))
            {
                SaveSettings();
            }
        };
        _host.ActiveCommandChanged += (_, _) => UpdateActiveTool();
        Selection.Changed += (_, _) => OnPropertyChanged(nameof(SelectionStatus));

        _factory = new DcadDockFactory();
        var layout = _factory.CreateLayout();
        _factory.InitLayout(layout);
        Layout = layout;
        // Views (M5-T13) and module document kinds (ADR 0016) open the same way; built-ins move from the first to the
        // second through U2.5, after which IViewContribution goes.
        _documentTypes =
        [
            .. Plugins.Views.Select(v => v.Id == BuiltInUiPlugin.SheetViewId
                ? new DocumentType(v.Id, v.Title, v.IsPerItem, v.OpenOnStart, v.CreateContent, SheetToolStrip, SheetStatusFields)
                : new DocumentType(v.Id, v.Title, v.IsPerItem, v.OpenOnStart, v.CreateContent, [], [])),
            .. Plugins.DocumentKinds.Select(k => new DocumentType(k.Id, k.Title, k.IsPerItem, k.OpenOnStart, k.CreateContent, k.ToolStrip, k.StatusFields)
            {
                ListDocuments = k.ListDocuments,
                StatusText = k.StatusText,
            }),
        ];
        ViewMenuItems = [.. _documentTypes.Where(v => !v.IsPerItem).Select(v => new ContributionMenuItem(v.Title, v.Id))];
        // Only commands that can run in the active workspace (SH-25): a menu item for another workspace's command would
        // only report "Unknown command".
        var visibleCommands = CommandLine.Registry.VisibleCommands.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        ToolsMenuItems = [.. Plugins.Commands.Where(c => c.MenuHeader is not null && visibleCommands.Contains(c.Name))
            .Select(c => new ContributionMenuItem(c.MenuHeader!, c.Name))];
        foreach (var view in _documentTypes.Where(v => v.OpenOnStart && !v.IsPerItem))
        {
            OpenView(view.Id, key: null, activate: false);
        }

        _factory.DockableClosed += (_, e) => OnDocumentClosed(e.Dockable);
        _factory.ActiveDockableChanged += (_, e) => OnDocumentActivated(e.Dockable);
        _factory.FocusedDockableChanged += (_, e) => OnDocumentActivated(e.Dockable);

        var settings = _settingsStore.Load();
        Theme = settings.Theme;
        Language = settings.Language;
        IsProjectPaneVisible = settings.ShowProjectPane;
        IsPropertiesPaneVisible = settings.ShowPropertiesPane;
        Output.IsOpen = settings.OutputOpen;
        IsGridEnabled = settings.GridEnabled;
        IsSnapEnabled = settings.SnapEnabled;
        IsOrthoEnabled = settings.OrthoEnabled;
        _host.DrawingModes = CurrentDrawingModes; // a saved value equal to the default raised no change
        Ribbon = new RibbonViewModel(RibbonCatalog.Schematic, RibbonBindings.For(this), this, RibbonCatalog.SchematicContextual);
        Selection.Changed += (_, _) => Ribbon.SetContext(SelectedKinds());
        _ribbonItemsByCommand = RibbonItemsByCommand();
        UpdateDocumentChrome(); // the tool strip is built from the ribbon's items
        CommandInput = new CommandInputViewModel(CommandLine, name => _ribbonItemsByCommand.GetValueOrDefault(name)?.Label);
        Palette = new CommandPaletteViewModel(
            Ribbon,
            CommandLine,
            ViewMenuItems.Select(v => (v.Header, (System.Windows.Input.ICommand)new RelayCommand(() => OpenView(v.Key)))));
        Backstage = new BackstageViewModel(Session);
        Help = new HelpSheetViewModel(
            Ribbon,
            CommandLine,
            id => Plugins.Workspaces.FirstOrDefault(w => string.Equals(w.Id, id, StringComparison.OrdinalIgnoreCase))?.Title);
        Workspaces = [.. Plugins.Workspaces.OrderBy(w => w.Order).Select(w => new WorkspaceItem(w.Id, w.Title, string.Equals(w.Id, ActiveWorkspace, StringComparison.OrdinalIgnoreCase)))];
        _initializing = false;
        UpdateTitle();
    }

    public IRootDock Layout { get; }

    /// <summary>The document tabs' control cache (see <see cref="DcadDockFactory.ControlRecycling"/>), bound on the window's DockControl.</summary>
    public Avalonia.Controls.Recycling.ControlRecycling ControlRecycling => _factory.ControlRecycling;

    /// <summary>The Schematic ribbon (docs/ui plan step U2.A); replaces the M5 menu bar except File.</summary>
    public RibbonViewModel Ribbon { get; }

    /// <summary>The on-canvas command input (SH-14).</summary>
    public CommandInputViewModel CommandInput { get; }

    /// <summary>The File backstage (SH-07).</summary>
    public BackstageViewModel Backstage { get; }

    /// <summary>The Help sheets: keyboard shortcuts, command reference, about (SH-17, SH-HELP-*).</summary>
    public HelpSheetViewModel Help { get; }

    /// <summary>
    /// Entries of the canvas context menu (SH-28) for the active sheet's selection: with symbols selected - Rotate, Mirror,
    /// Properties…, Delete; with only wires, labels or texts - Properties…, Delete; with nothing - Repeat the last command and Fit
    /// content. Properties… is always last before Delete; entries that cannot run are left out (not greyed).
    /// Workspace steps add their own entries (SC-CTX-*).
    /// </summary>
    public IReadOnlyList<ContextMenuEntry> CanvasMenuEntries()
    {
        string Item(string id) => RibbonStrings.Get(RibbonStrings.ItemKey(id));
        RelayCommand Typed(string command) => new(() => CommandLine.Invoke(command));
        string? Alias(string command) =>
            CommandLine.Registry.TryResolve(command, out var descriptor) && descriptor!.Aliases.Count > 0 ? descriptor.Aliases[0] : null;
        // The active canvas's own selection (what ROTATE / DELETE act on), not the shared one: that may still hold
        // another sheet's symbols or grid-selected devices, and it has no labels or texts.
        var sheet = ActiveSheet is { IsRemoved: false } active ? active : null;
        var entries = new List<ContextMenuEntry>();
        if (sheet is null || sheet.State.Selected.Count == 0)
        {
            if (CommandLine.LastCommand is { } last)
            {
                entries.Add(new ContextMenuEntry(Strings.ContextRepeat.Replace("{0}", last, StringComparison.Ordinal), "Enter", Typed(last)));
            }

            entries.Add(new ContextMenuEntry(Item("SR-VIEW-02"), "Ctrl+8", FitContentCommand));
            return entries;
        }

        if (sheet.SelectedSymbols.Count > 0)
        {
            entries.Add(new ContextMenuEntry(Item("SR-HOME-10"), Alias("ROTATE"), Typed("ROTATE")));
            entries.Add(new ContextMenuEntry(Item("SR-HOME-11"), Alias("MIRROR"), Typed("MIRROR")));
        }

        entries.Add(new ContextMenuEntry(Item("SR-HOME-14") + "…", "Ctrl+E", ShowPropertiesCommand, IsSeparatorBefore: entries.Count > 0));
        entries.Add(new ContextMenuEntry(Item("SR-HOME-13"), "Del", DeleteSelectionCommand));
        return entries;
    }

    /// <summary>Ctrl+8 (SH-17): fit the content of the active page.</summary>
    [RelayCommand]
    private void FitContent() => CommandLine.Invoke("ZOOM E");

    /// <summary>F9 (SH-17): run DRC.</summary>
    [RelayCommand]
    private void RunDrc() => CommandLine.Invoke("DRC");

    /// <summary>Ctrl+E (SH-17): show the Properties of the selection (left column and its Properties part).</summary>
    [RelayCommand]
    private void ShowProperties()
    {
        IsProjectPaneVisible = true;
        IsPropertiesPaneVisible = true;
    }

    /// <summary>The command palette (SH-15).</summary>
    public CommandPaletteViewModel Palette { get; }

    /// <summary>Navigation tabs of the left column (SH-08): Project · Design · Parts, then plugin panels.</summary>
    public IReadOnlyList<PanelTabViewModel> NavTabs { get; }

    /// <summary>The Output panel (SH-12) with the command line, DRC, find results and command history tabs.</summary>
    public OutputViewModel Output { get; }

    /// <summary>The toast over the drawing (SH-16).</summary>
    public ToastViewModel Toast { get; } = new();

    /// <summary>The quick tool strip at the right of the drawing (SH-11): the tools of the active document's kind;
    /// empty (and hidden) for a table, a plugin view without tools, or no document.</summary>
    public IReadOnlyList<ToolStripItemViewModel> ToolStrip
    {
        get => _toolStrip;
        private set
        {
            if (SetProperty(ref _toolStrip, value))
            {
                OnPropertyChanged(nameof(HasToolStrip));
            }
        }
    }

    public bool HasToolStrip => ToolStrip.Count > 0;

    /// <summary>Status bar (SH-13): the drawing aids are shown while the active document's kind lists them.</summary>
    public bool ShowsGridField => _statusFields.Contains(GridField, StringComparer.OrdinalIgnoreCase);

    public bool ShowsSnapField => _statusFields.Contains(SnapField, StringComparer.OrdinalIgnoreCase);

    public bool ShowsOrthoField => _statusFields.Contains(OrthoField, StringComparer.OrdinalIgnoreCase);

    /// <summary>Title bar (SH-02): project name with the unsaved marker, or the app name.</summary>
    public string ProjectTitle => Session.Store is null ? "dcad" : $"{Session.ProjectName}{(Session.IsDirty ? "*" : string.Empty)}";

    /// <summary>Title bar (SH-02): the active page ("2 · Lights"), or empty.</summary>
    public string DocumentTitle => ActiveSheet is { IsRemoved: false } sheet ? sheet.Title : string.Empty;

    /// <summary>Status bar (SH-13): "3 selected", or empty when nothing is selected.</summary>
    public string SelectionStatus
    {
        get
        {
            var s = Selection.Current;
            var count = s.Devices.Count + s.Wires.Count;
            return count == 0 ? string.Empty : Strings.StatusSelected.Replace("{0}", count.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }
    }

    /// <summary>Status bar (SH-13): the active document's field from its kind (<see cref="IDocumentKind.StatusText"/>),
    /// else for the App's page "Page 2/5", or empty.</summary>
    public string PageStatus
    {
        get
        {
            if (Session.Store is { } open && _host.ActiveDocument is { } active
                && _documentTypes.FirstOrDefault(t => t.Id == active.Kind)?.StatusText is { } status)
            {
                return FromContribution(active.Kind, () => status(open.Current, active.Key)) ?? string.Empty;
            }

            if (Session.Store is not { } store || ActiveSheet is not { IsRemoved: false } sheet
                || !store.Current.Sheets.TryGetValue(sheet.SheetId, out var page))
            {
                return string.Empty;
            }

            return Strings.StatusPage
                .Replace("{0}", page.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{1}", store.Current.Sheets.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }
    }

    /// <summary>UI language code shown at the end of the status bar.</summary>
    public string LanguageCode => Language.ToUpperInvariant();

    [RelayCommand]
    private void SelectNavTab(PanelTabViewModel tab)
    {
        SelectedNavTab = tab;
        IsProjectPaneVisible = true;
    }

    /// <summary>Ctrl+B (SH-08).</summary>
    [RelayCommand]
    private void ToggleLeftColumn() => IsProjectPaneVisible = !IsProjectPaneVisible;

    partial void OnSelectedNavTabChanged(PanelTabViewModel? oldValue, PanelTabViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }
    }

    partial void OnLanguageChanged(string value) => OnPropertyChanged(nameof(LanguageCode));

    /// <summary>The tool strip and status fields of the active document's kind (SH-11, SH-13); a kind's strip is built
    /// once, so its items keep their pressed state across tab switches.</summary>
    private void UpdateDocumentChrome()
    {
        var type = _host.ActiveDocument is { } document ? _documentTypes.FirstOrDefault(t => t.Id == document.Kind) : null;
        _statusFields = type?.StatusFields ?? [];
        OnPropertyChanged(nameof(ShowsGridField));
        OnPropertyChanged(nameof(ShowsSnapField));
        OnPropertyChanged(nameof(ShowsOrthoField));
        if (Ribbon is null)
        {
            return; // still constructing: the constructor builds the strip once the ribbon exists
        }

        if (type is null)
        {
            ToolStrip = [];
        }
        else if (_toolStrips.TryGetValue(type.Id, out var items))
        {
            ToolStrip = items;
        }
        else
        {
            ToolStrip = _toolStrips[type.Id] = BuildToolStrip(type.ToolStrip);
        }

        UpdateActiveTool();
    }

    /// <summary>Tool strip items for typed command lines ("WIRE", "ZOOM E"; "-" = separator), with the icon and label
    /// of the ribbon item running the same command, else a generic icon and the command name.</summary>
    private List<ToolStripItemViewModel> BuildToolStrip(IReadOnlyList<string> commands) =>
        [.. commands.Select(command =>
        {
            if (command == ToolStripSeparator)
            {
                return new ToolStripItemViewModel(string.Empty, string.Empty, null, null);
            }

            var name = command.Split(' ')[0];
            var ribbon = _ribbonItemsByCommand.GetValueOrDefault(name);
            return new ToolStripItemViewModel(ribbon?.Icon ?? "terminal", ribbon?.Label ?? name, new RelayCommand(() => CommandLine.Invoke(command)), command);
        })];

    /// <summary>The running tool is shown on the tool strip (SH-11) and pressed on the ribbon (SH-05); command names
    /// match case-insensitively, as on the ribbon (a module may list "wire").</summary>
    private void UpdateActiveTool()
    {
        var running = CommandLine.ActiveCommandName ?? "SELECT";
        foreach (var item in ToolStrip)
        {
            item.IsActive = item.CommandName is { } name && string.Equals(name.Split(' ')[0], running, StringComparison.OrdinalIgnoreCase);
        }

        Ribbon?.SetActiveCommand(CommandLine.ActiveCommandName);
    }

    /// <summary>The first ribbon item running each typed command (WIRE → the Insert tab's Wire), for the command
    /// input's suggestions and the tool strip's icons and labels; built once, the ribbon does not change.</summary>
    private Dictionary<string, RibbonItemViewModel> RibbonItemsByCommand()
    {
        var items = new Dictionary<string, RibbonItemViewModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items))
        {
            if (item.CommandName is { } name)
            {
                items.TryAdd(name, item);
            }
        }

        return items;
    }

    /// <summary>Entity kinds of the shared selection, for the contextual ribbon tabs (SH-06).</summary>
    private HashSet<string> SelectedKinds()
    {
        var s = Selection.Current;
        var kinds = new HashSet<string>(StringComparer.Ordinal);
        if (!s.Wires.IsEmpty)
        {
            kinds.Add("wire");
        }

        if (!s.Symbols.IsEmpty)
        {
            kinds.Add("symbol");
        }

        return kinds;
    }

    /// <summary>Save feedback (SH-16): a success toast and the status-bar time, or an error toast that stays and
    /// opens the Output panel.</summary>
    private void OnSavingChanged()
    {
        if (Session.IsSaving)
        {
            _errorBeforeSave = Session.LastError;
            return;
        }

        if (Session.LastError is { } error && !ReferenceEquals(error, _errorBeforeSave))
        {
            Toast.ShowError(Strings.ToastSaveFailed.Replace("{0}", error, StringComparison.Ordinal));
            CommandLine.Report(error);
            Output.Show(OutputViewModel.OutputTabId);
            return;
        }

        SavedText = DateTime.Now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        Toast.ShowSuccess(Strings.ToastSaved.Replace("{0}", SavedText, StringComparison.Ordinal));
    }

    public ProjectSessionViewModel Session { get; }

    public CommandLineViewModel CommandLine { get; }

    /// <summary>The host the shell hands its modules and plugins (<see cref="IUiHost"/>).</summary>
    public IUiHost Host => _host;

    public ProjectTreeViewModel ProjectTree { get; }

    public PropertiesViewModel Properties { get; }

    public DrcPanelViewModel Drc { get; }

    /// <summary>Every registered contribution: the built-in UI, the basic DRC and the plugins passed in (M5-T13).</summary>
    public PluginRegistry Plugins { get; }

    /// <summary>The active workspace's id: the scope typed commands resolve in first (SH-25).</summary>
    public string? ActiveWorkspace => CommandLine.Registry.ActiveScope;

    /// <summary>The workspace selector (SH-04): the registered workspaces (ADR 0016), in order.</summary>
    public IReadOnlyList<WorkspaceItem> Workspaces { get; }

    /// <summary>View menu: the single-instance registered views (Devices, plugin views), then the single-instance module
    /// document kinds (Wires).</summary>
    public IReadOnlyList<ContributionMenuItem> ViewMenuItems { get; }

    /// <summary>Tools menu: registered commands that asked for a menu item.</summary>
    public IReadOnlyList<ContributionMenuItem> ToolsMenuItems { get; }

    public bool HasToolsMenuItems => ToolsMenuItems.Count > 0;

    /// <summary>Opens (or activates) a registered view; sheets (the per-item "dcad.sheet" view) by their id.</summary>
    public void OpenView(string viewId, string? key = null) => OpenView(viewId, key, activate: true);

    private void OpenView(string viewId, string? key, bool activate)
    {
        ArgumentNullException.ThrowIfNull(viewId);
        if (_documentTypes.FirstOrDefault(v => v.Id == viewId) is not { } view)
        {
            CommandLine.Report($"No view '{viewId}'.");
            return;
        }

        if (view.Id == BuiltInUiPlugin.SheetViewId)
        {
            if (Guid.TryParse(key, out var sheet))
            {
                OpenSheet(new SheetId(sheet));
            }

            return;
        }

        if (view.IsPerItem && key is null)
        {
            CommandLine.Report($"View '{viewId}' needs an item to show.");
            return;
        }

        // The open tabs are looked up by what they show, wherever they are (a tab floated out of the main window too).
        var reference = new DocumentRef(view.Id, key);
        if (OpenDocument(reference) is { } open)
        {
            if (activate)
            {
                _factory.Activate(open);
                SetActiveDocument(reference);
            }

            return;
        }

        var dockId = ViewDocumentPrefix + view.Id + (key is null ? string.Empty : ":" + key);
        var document = _factory.AddViewDocument(dockId, view.Title, () => ContentOrError(view.Title, () => view.Create(_host, key)), activate: false);
        AddOpenDocument(document, reference, activate);
        RefreshItemTitles();
    }

    /// <summary>The open tab showing <paramref name="reference"/>, or null.</summary>
    private IDockable? OpenDocument(DocumentRef reference) => _openDocuments.FirstOrDefault(d => d.Value == reference).Key;

    /// <summary>Records an added tab before activating it: Dock announces the activation at once, and the tab must
    /// already be known as a document then.</summary>
    private void AddOpenDocument(IDockable document, DocumentRef reference, bool activate)
    {
        _openDocuments[document] = reference;
        if (activate)
        {
            _factory.Activate(document);
            SetActiveDocument(reference);
        }
    }

    /// <summary>Closes the tab showing that view or document kind and item, if one is open (<see cref="IUiHost.CloseView"/>).</summary>
    public void CloseView(string viewId, string? key = null)
    {
        ArgumentNullException.ThrowIfNull(viewId);
        if (viewId == BuiltInUiPlugin.SheetViewId)
        {
            if (Guid.TryParse(key, out var sheet))
            {
                CloseSheet(new SheetId(sheet));
            }

            return;
        }

        if (OpenDocument(new DocumentRef(viewId, key)) is { } document)
        {
            _factory.CloseDockable(document);
        }
    }

    /// <summary>The open sheet editor a document is, or null for any other document (a table, a plugin view).</summary>
    private SheetEditorViewModel? SheetOf(DocumentRef? document) =>
        document is { Kind: BuiltInUiPlugin.SheetViewId, Key: { } key } && Guid.TryParse(key, out var id)
        && _openSheets.TryGetValue(new SheetId(id), out var open)
            ? open.Editor
            : null;

    /// <summary>A kind of document tab the shell can open: a registered view or a module's document kind.</summary>
    private sealed record DocumentType(
        string Id,
        string Title,
        bool IsPerItem,
        bool OpenOnStart,
        Func<IUiHost, string?, object> Create,
        IReadOnlyList<string> ToolStrip,
        IReadOnlyList<string> StatusFields)
    {
        /// <summary>A document kind's titles per item (<see cref="IDocumentKind.ListDocuments"/>); null for a view.</summary>
        public Func<ProjectDocument, IReadOnlyList<DocumentEntry>>? ListDocuments { get; init; }

        /// <summary>A document kind's status-bar field (<see cref="IDocumentKind.StatusText"/>); null for a view.</summary>
        public Func<ProjectDocument, string?, string?>? StatusText { get; init; }
    }

    [RelayCommand]
    private void OpenViewFromMenu(string viewId) => OpenView(viewId);

    [RelayCommand]
    private void RunContributedCommand(string name) => CommandLine.Invoke(name);

    /// <summary>The Settings dialog's pages: every registered settings page, created now.</summary>
    public IReadOnlyList<SettingsPageItem> CreateSettingsPages() =>
        [.. Plugins.SettingsPages.Select(p => new SettingsPageItem(p.Title, p.CreateContent(_host)))];

    /// <summary>The selection shared by the Project panel, Devices grid, every sheet canvas and Properties (M5-T9).</summary>
    public SelectionModel Selection { get; } = new();

    /// <summary>Placing a device from the Project panel arms PLACEDEVICE on the active sheet (the next click places it).</summary>
    public void PlaceDeviceOnActiveSheet(DeviceId deviceId)
    {
        if (ActiveSheet is not { IsRemoved: false } sheet)
        {
            CommandLine.Report("PLACEDEVICE: open a sheet first.");
            return;
        }

        sheet.UsePlaceDevice(deviceId);
    }

    /// <summary>New-wire defaults shared by every sheet editor ("last used" CSA/color, docs/07-ui-ux.md section 5).</summary>
    public WireDefaults WireDefaults { get; } = new();

    public IReadOnlyCollection<SheetEditorViewModel> OpenSheets => _openSheets.Values.Select(s => s.Editor).ToList();

    /// <summary>Shows <paramref name="sheetId"/> in a tab (activating it if already open) and makes it the active sheet.</summary>
    public SheetEditorViewModel? OpenSheet(SheetId sheetId)
    {
        if (Session.Store is not { } store || !store.Current.Sheets.ContainsKey(sheetId))
        {
            return null;
        }

        if (_openSheets.TryGetValue(sheetId, out var open))
        {
            _factory.Activate(open.Document);
            SetActiveDocument(_openDocuments[open.Document]);
            return open.Editor;
        }

        var editor = new SheetEditorViewModel(store, sheetId, WireDefaults, _host.Selection);
        var modes = _host.DrawingModes;
        editor.ApplyModes(modes.Grid, modes.Snap, modes.Ortho);
        editor.Message += (_, message) => _host.Report(message);
        editor.SecondWireQuestion += (_, prompt) => _host.Ask("WIRE", prompt, answer =>
        {
            editor.AnswerSecondWire(answer);
            return null;
        });
        editor.SheetRemoved += (_, _) => CloseSheet(sheetId);
        editor.PendingWireEnded += (_, completed) => EndPendingWire(completed);
        _editors[sheetId] = editor;
        var sheetView = Plugins.Views.Single(v => v.Id == BuiltInUiPlugin.SheetViewId);
        var document = _factory.AddViewDocument(SheetDocumentPrefix + sheetId, editor.Title, () => sheetView.CreateContent(_host, sheetId.ToString()), activate: false, titleSource: editor);
        _openSheets[sheetId] = (editor, document);
        AddOpenDocument(document, new DocumentRef(BuiltInUiPlugin.SheetViewId, sheetId.ToString()), activate: true);
        return editor;
    }

    /// <summary>The Delete key: the same DELETE command the command line runs (docs/07-ui-ux.md section 4).</summary>
    [RelayCommand]
    private void DeleteSelection() => CommandLine.Invoke("DELETE");

    void ISchematicHost.NewDevice() => NewDeviceCommand.Execute(null);

    /// <summary>The wire broken off-sheet and waiting for its other pin on another sheet (docs/07-ui-ux.md section 6), or null.</summary>
    public PendingOffSheetWire? PendingWire => _pendingWire;

    bool ISchematicHost.BeginPendingWire() => BeginPendingWire();

    /// <summary>OFFSHEET + Enter: the active sheet's wire becomes pending; whichever other sheet is activated next continues it.</summary>
    public bool BeginPendingWire()
    {
        if (ActiveSheet is not { IsRemoved: false } sheet || sheet.BreakWireOffSheet() is not { } pending)
        {
            return false;
        }

        _pendingWire = pending;
        CommandLine.Report(Strings.PendingWireStarted);
        return true;
    }

    private void EndPendingWire(bool completed)
    {
        if (_pendingWire is null)
        {
            return;
        }

        _pendingWire = null;
        foreach (var (editor, _) in _openSheets.Values)
        {
            editor.DropPendingWire();
        }

        CommandLine.Report(completed ? Strings.PendingWireCompleted : Strings.PendingWireCancelled);
    }

    partial void OnActiveSheetChanged(SheetEditorViewModel? value)
    {
        OnPropertyChanged(nameof(DocumentTitle));
        OnPropertyChanged(nameof(PageStatus));
        if (_pendingWire is { } pending && value is { IsRemoved: false } && value.SheetId != pending.Sheet)
        {
            value.ContinuePendingWire(pending);
        }
    }

    void ISchematicHost.PickPin(Action<PinRef> picked) => _ = PickPinAsync(picked);

    /// <summary>Shows the pin list for the wire being drawn on the active sheet and hands the chosen pin to <paramref name="picked"/>.</summary>
    public async Task PickPinAsync(Action<PinRef> picked)
    {
        ArgumentNullException.ThrowIfNull(picked);
        if (Session.Store is not { } store)
        {
            return;
        }

        var viewModel = new PinPickerViewModel(store.Current, store.Context.Parts, ActiveSheet?.RoutingStartPin);
        if (await _pinPickerDialogs.PickAsync(viewModel) is { } pin)
        {
            picked(pin);
        }
    }

    /// <summary>Ctrl+PgDn: the next sheet by number (opening its tab).</summary>
    [RelayCommand]
    private void NextSheet() => StepSheetOrInvoke("NEXTPAGE", +1);

    /// <summary>Ctrl+PgUp: the previous sheet by number.</summary>
    [RelayCommand]
    private void PreviousSheet() => StepSheetOrInvoke("PREVPAGE", -1);

    /// <summary>The page keys and buttons run the typed command, except while another command waits for input (a
    /// prompt, a question): then the page changes under it, as before, instead of starting a command that would silently
    /// drop the waiting one.</summary>
    private void StepSheetOrInvoke(string command, int step)
    {
        if (CommandLine.ActiveCommandName is not null)
        {
            StepSheet(step);
        }
        else
        {
            CommandLine.Invoke(command);
        }
    }

    void ISchematicHost.StepSheet(int offset) => StepSheet(offset);

    private void StepSheet(int step)
    {
        if (Session.Store is not { } store || store.Current.Sheets.Count == 0)
        {
            return;
        }

        var sheets = store.Current.Sheets.Values.OrderBy(s => s.Number).ToList();
        var index = ActiveSheet is { } active ? sheets.FindIndex(s => s.Id == active.SheetId) : -1;
        var next = index < 0 ? 0 : (index + step + sheets.Count) % sheets.Count;
        OpenSheet(sheets[next].Id);
    }

    /// <summary>The DRC command: runs the rules, shows the DRC list, and returns the summary for the command line.</summary>
    string ISchematicHost.RunDrc()
    {
        var summary = Drc.Run();
        Output.Show(OutputViewModel.DrcTabId);
        Toast.ShowSuccess(summary);
        return summary;
    }

    bool IShellViews.RevealSelection() => RevealSelection(Selection.Current) is not null;

    Task IShellViews.ShowDialogAsync(object dialog) => _dialogs.ShowAsync(dialog);

    /// <summary>Open tabs of per-item document kinds take their titles from the kind's list (a page renamed while its tab
    /// is in the background, too); a kind listing no entry for an open tab leaves its title alone.</summary>
    private void RefreshItemTitles()
    {
        if (Session.Store?.Current is not { } document)
        {
            return;
        }

        foreach (var group in _openDocuments.GroupBy(d => d.Value.Kind))
        {
            if (_documentTypes.FirstOrDefault(t => t.Id == group.Key) is not { IsPerItem: true, ListDocuments: { } list })
            {
                continue;
            }

            // A module's or plugin's list: one that throws or repeats a key must not break the store's change event.
            var titles = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in FromContribution(group.Key, () => list(document)) ?? [])
            {
                if (entry.Key is { } entryKey)
                {
                    titles.TryAdd(entryKey, entry.Title);
                }
            }

            foreach (var (tab, reference) in group)
            {
                if (reference.Key is { } key && titles.TryGetValue(key, out var title))
                {
                    tab.Title = title;
                }
            }
        }
    }

    private void OnStoreDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        RefreshItemTitles();
        OnPropertyChanged(nameof(PageStatus));
    }

    /// <summary>
    /// Shows <paramref name="selection"/> on a sheet (M5-T10, "click to zoom to entity"): the active sheet if it draws
    /// any of it, else the lowest-numbered sheet that does; opens that tab and zooms to the selected items there. A
    /// selection of a page alone opens that page.
    /// </summary>
    public SheetEditorViewModel? RevealSelection(SelectionSet selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (Session.Store is not { } store)
        {
            return null;
        }

        bool Shows(Sheet sheet) =>
            sheet.Symbols.Values.Any(s => selection.Devices.Contains(s.DeviceId) || selection.Symbols.Contains(s.Id))
            || sheet.WireGraphics.Values.Any(g => selection.Wires.Contains(g.WireId));

        // The page the selection names, then the active page, then the lowest-numbered page drawing any of it.
        var named = selection.Sheet is { } namedId && store.Current.Sheets.TryGetValue(namedId, out var namedPage) ? namedPage : null;
        var target = named is not null && Shows(named)
            ? named.Id
            : ActiveSheet is { IsRemoved: false, Sheet: { } active } && Shows(active)
                ? active.Id
                : store.Current.Sheets.Values.OrderBy(s => s.Number).FirstOrDefault(Shows)?.Id;
        if (target is null
            && selection is { Devices.IsEmpty: true, Wires.IsEmpty: true, Symbols.IsEmpty: true, Sheet: { } page }
            && store.Current.Sheets.ContainsKey(page))
        {
            return OpenSheet(page);
        }

        if (target is not { } sheetId)
        {
            CommandLine.Report(Strings.RevealNothingDrawn);
            return null;
        }

        var editor = OpenSheet(sheetId);
        editor?.ZoomToSelection();
        return editor;
    }

    void ISchematicHost.NewSheet() => NewSheetCommand.Execute(null);

    /// <summary>Adds a sheet numbered after the last one, on the A3 landscape template, and opens it.</summary>
    [RelayCommand(CanExecute = nameof(HasOpenProject))]
    private void NewSheet()
    {
        if (Session.Store is not { } store)
        {
            return;
        }

        var number = store.Current.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1;
        var sheet = new Sheet { Id = SheetId.New(), Number = number, TemplateId = SheetTemplateDefaults.A3LandscapeId };
        var result = store.Execute(new AddSheet(sheet));
        if (!result.Succeeded)
        {
            CommandLine.Report($"NEWSHEET: {string.Join("; ", result.Errors.Select(e => e.Message))}");
            return;
        }

        OpenSheet(sheet.Id);
    }

    private void OnProjectChanged()
    {
        if (ReferenceEquals(_sheetsStore, Session.Store))
        {
            return;
        }

        foreach (var sheetId in _openSheets.Keys.ToList())
        {
            CloseSheet(sheetId);
        }

        // A per-item tab names an item of the project that was open (as a page tab does): it closes with it.
        foreach (var tab in _openDocuments.Where(d => d.Value.Key is not null).Select(d => d.Key).ToList())
        {
            _factory.CloseDockable(tab);
        }

        Selection.Attach(Session.Store);
        _pendingWire = null;

        if (_sheetsStore is { } previous)
        {
            previous.DocumentChanged -= OnStoreDocumentChanged;
        }

        _sheetsStore = Session.Store;
        if (_sheetsStore is { } current)
        {
            current.DocumentChanged += OnStoreDocumentChanged;
        }

        if (Session.Store?.Current.Sheets.Values.OrderBy(s => s.Number).FirstOrDefault() is { } first)
        {
            OpenSheet(first.Id);
        }
    }

    private void CloseSheet(SheetId sheetId)
    {
        if (_openSheets.TryGetValue(sheetId, out var open))
        {
            _factory.CloseDockable(open.Document);
            RemoveSheet(sheetId);
        }
    }

    private void RemoveSheet(SheetId sheetId)
    {
        if (!_openSheets.Remove(sheetId, out var open))
        {
            return;
        }

        _editors.Remove(sheetId);
        open.Editor.Dispose();
        ActiveSheet = SheetOf(_host.ActiveDocument); // the removed page is no longer one
    }

    /// <summary>The content of a panel or document tab supplied by a module or plugin, created when the tab is first
    /// shown. Content that fails to build (a module or plugin bug) shows the error in its tab and in Output instead of
    /// breaking the shell: one broken contribution never takes the app down.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around module and plugin UI.")]
    private object ContentOrError(string title, Func<object> create)
    {
        try
        {
            return create();
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            var message = string.Format(System.Globalization.CultureInfo.CurrentCulture, ContributionFailedFormat, title, ex.Message);
            CommandLine.Report(message);
            return new PlaceholderViewModel(title, message);
        }
    }

    /// <summary>The fault barrier around a module's or plugin's document-kind callback (titles, status text): a bug there
    /// is reported and yields null instead of reaching the store's change event or a binding.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around module and plugin callbacks.")]
    private T? FromContribution<T>(string kind, Func<T?> read)
        where T : class
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            CommandLine.Report(string.Format(System.Globalization.CultureInfo.CurrentCulture, ContributionFailedFormat, kind, ex.Message));
            return null;
        }
    }

    private void OnDocumentClosed(IDockable? dockable)
    {
        if (TrySheetOf(dockable, out var sheetId))
        {
            RemoveSheet(sheetId);
        }

        if (dockable is null)
        {
            return;
        }

        _factory.ReleaseContent(dockable);
        if (!_openDocuments.Remove(dockable, out var closed))
        {
            return;
        }

        if (closed == _host.ActiveDocument)
        {
            // Dock picks the tab shown next (it may have said so already, or not at all): ask the closed tab's dock.
            SetActiveDocument(dockable.Owner is IDock { ActiveDockable: { } next } && !ReferenceEquals(next, dockable)
                                   && _openDocuments.TryGetValue(next, out var shown)
                ? shown
                : null);
        }

        // Announced once the closed tab is no longer the active document, so a handler never sees it as current.
        _host.OnDocumentClosed(closed);
    }

    /// <summary>A document tab activated becomes the active document (a table or the Welcome tab too: commands acting on
    /// "the current page" then find none, ARCH-02); a panel getting focus changes nothing.</summary>
    private void OnDocumentActivated(IDockable? dockable)
    {
        if (dockable is null || !_openDocuments.TryGetValue(dockable, out var document))
        {
            if (dockable is Dock.Model.Controls.IDocument)
            {
                SetActiveDocument(null);
            }

            return;
        }

        SetActiveDocument(document);
    }

    private bool TrySheetOf(IDockable? dockable, out SheetId sheetId)
    {
        sheetId = default;
        return dockable?.Id is { } id
               && id.StartsWith(SheetDocumentPrefix, StringComparison.Ordinal)
               && Guid.TryParse(id.AsSpan(SheetDocumentPrefix.Length), out var guid)
               && _openSheets.ContainsKey(sheetId = new SheetId(guid));
    }

    private void ApplyModesToSheets()
    {
        var modes = _host.DrawingModes;
        foreach (var (editor, _) in _openSheets.Values)
        {
            editor.ApplyModes(modes.Grid, modes.Snap, modes.Ortho);
        }
    }

    private void UpdateTitle()
    {
        Title = Session.Store is null ? "dcad" : $"{Session.ProjectName}{(Session.IsDirty ? "*" : string.Empty)} - dcad";
        OnPropertyChanged(nameof(ProjectTitle));
        OnPropertyChanged(nameof(PageStatus));
    }

    [RelayCommand]
    private void SetThemeLight() => Theme = AppTheme.Light;

    [RelayCommand]
    private void SetThemeDark() => Theme = AppTheme.Dark;

    [RelayCommand]
    private void SetThemeSystem() => Theme = AppTheme.System;

    [RelayCommand]
    private void SetLanguageEnglish() => SetLanguage("en");

    [RelayCommand]
    private void SetLanguageVietnamese() => SetLanguage("vi");

    [RelayCommand]
    private void ToggleGrid() => IsGridEnabled = !IsGridEnabled;

    [RelayCommand]
    private void ToggleSnap() => IsSnapEnabled = !IsSnapEnabled;

    [RelayCommand]
    private void ToggleOrtho() => IsOrthoEnabled = !IsOrthoEnabled;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => CommandLine.Invoke("UNDO");

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => CommandLine.Invoke("REDO");

    public bool CanUndo => Session.CanUndo;

    public bool CanRedo => Session.CanRedo;

    public bool HasOpenProject => Session.Store is not null;

    /// <summary>NEWDEVICE (M5-T6): the menu item and the ND command line alias both land here.</summary>
    [RelayCommand(CanExecute = nameof(HasOpenProject))]
    private async Task NewDeviceAsync()
    {
        if (Session.Store is not { } store)
        {
            return;
        }

        await _newDeviceDialogs.ShowAsync(new NewDeviceViewModel(store, Session.Library.Parts));
    }

    partial void OnThemeChanged(AppTheme value)
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = value switch
            {
                AppTheme.Light => ThemeVariant.Light,
                AppTheme.Dark => ThemeVariant.Dark,
                _ => ThemeVariant.Default,
            };
        }

        SaveSettings();
    }

    partial void OnIsProjectPaneVisibleChanged(bool value) => SaveSettings();

    partial void OnIsPropertiesPaneVisibleChanged(bool value) => SaveSettings();

    private DrawingModes CurrentDrawingModes => new(IsGridEnabled, IsSnapEnabled, IsOrthoEnabled);

    /// <summary>A status-bar toggle changed: the host tells every drawing document, and the setting is saved.</summary>
    private void OnDrawingModesChanged()
    {
        _host.DrawingModes = CurrentDrawingModes;
        ApplyModesToSheets();
        SaveSettings();
    }

    /// <summary>The one place the active document changes: the host tells modules, and the shell's own
    /// <see cref="ActiveSheet"/> follows directly (not through a host event, whose fault barrier would hide a shell bug).</summary>
    private void SetActiveDocument(DocumentRef? document)
    {
        var kindChanged = _host.ActiveDocument?.Kind != document?.Kind;
        _host.ActiveDocument = document;
        ActiveSheet = SheetOf(document);
        OnPropertyChanged(nameof(PageStatus));
        if (kindChanged)
        {
            UpdateDocumentChrome();
        }
    }

    partial void OnIsGridEnabledChanged(bool value) => OnDrawingModesChanged();

    partial void OnIsSnapEnabledChanged(bool value) => OnDrawingModesChanged();

    partial void OnIsOrthoEnabledChanged(bool value) => OnDrawingModesChanged();

    private void SetLanguage(string cultureCode)
    {
        if (Language == cultureCode)
        {
            return;
        }

        Language = cultureCode;
        LanguageChangeNotice = Strings.StatusLanguageRestartNotice;
        SaveSettings();
    }

    private void SaveSettings()
    {
        if (_initializing)
        {
            return;
        }

        // Load-then-with, not a fresh AppSettings { ... }: ProjectSessionViewModel also persists to
        // this same file (RecentProjects) - overwriting the whole record here would wipe that out.
        var current = _settingsStore.Load();
        _settingsStore.Save(current with
        {
            Theme = Theme,
            Language = Language,
            ShowProjectPane = IsProjectPaneVisible,
            ShowPropertiesPane = IsPropertiesPaneVisible,
            OutputOpen = Output.IsOpen,
            GridEnabled = IsGridEnabled,
            SnapEnabled = IsSnapEnabled,
            OrthoEnabled = IsOrthoEnabled,
        });
    }
}
