// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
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
using Dcad.Plugins.DrcBasic;
using Dcad.Sdk.Library;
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
public sealed partial class MainWindowViewModel : ObservableObject, IShellCommands, IShellViews
{
    private const string GridField = "grid";
    private const string SnapField = "snap";
    private const string OrthoField = "ortho";

    private const string ViewDocumentPrefix = "View:";
    private const string WelcomeDocumentId = "Welcome";

    private readonly DcadDockFactory _factory;
    private readonly AppSettingsStore _settingsStore;

    /// <summary>CR-05: letters on a drawing open the command input (CAD-style typing) instead of running their shortcut. Follows Settings at once.</summary>
    public bool CadCommandTyping { get; private set; }

    /// <summary>CR-20: whether a command's question is typed in the input by the pointer (and / opens it); off, the window asks
    /// it in a dialog. Follows Settings at once.</summary>
    public bool UsesCommandInput => _commandLine || CadCommandTyping;

    private bool _commandLine;
    private readonly IDialogService _dialogs;
    private readonly UiHost _host;
    private readonly Dictionary<IDockable, DocumentRef> _openDocuments = [];
    private IReadOnlyList<string> _statusFields = [];

    private Dictionary<string, RibbonItemViewModel> _ribbonItemsByCommand = [];
    private DocumentStore? _sheetsStore;

    private IDockable? _welcomeTab;
    private bool _initializing = true;

    [ObservableProperty]
    private string _title = "DCAD One";

    /// <summary>The left column (SH-08; Ctrl+B): the workspace's navigators, docked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLeftColumn), nameof(IsLeftDocked))]
    private bool _isProjectPaneVisible = true;

    /// <summary>SH-08: the collapsed left column is shown over the drawing, until the drawing is clicked or it is pinned.
    /// A moment's state, never saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLeftColumn))]
    [NotifyPropertyChangedFor(nameof(LeftColumnSpan))]
    private bool _isLeftColumnSlidOut;

    /// <summary>The right column (Properties, SH-09, CR-10) docked; false = collapsed to its strip.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsRightColumn), nameof(IsRightDocked))]
    private bool _isPropertiesPaneVisible = true;

    /// <summary>The collapsed right column shown over the drawing, until the drawing is clicked or it is pinned. A
    /// moment's state, never saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsRightColumn))]
    [NotifyPropertyChangedFor(nameof(RightColumnStart))]
    [NotifyPropertyChangedFor(nameof(RightColumnSpan))]
    private bool _isRightColumnSlidOut;

    /// <summary>The Properties panel shows its History tab rather than the selection's properties (SH-29). Not saved.</summary>
    [ObservableProperty]
    private bool _isHistoryTabSelected;

    /// <summary>F11 (SH-18, SH-VIEW-06): the window covers the screen; the window applies it.</summary>
    [ObservableProperty]
    private bool _isFullScreen;

    /// <summary>Ctrl+Shift+F (SH-18, SH-VIEW-05): ribbon collapsed, both columns and Output hidden; off restores them.</summary>
    [ObservableProperty]
    private bool _isFocusMode;

    private (bool RibbonCollapsed, bool LeftColumn, bool Properties, bool Output)? _beforeFocusMode;

    /// <summary>Width of the left column (SH-08); the window saves it once a resize ends (<see cref="SaveLayout"/>).</summary>
    [ObservableProperty]
    private double _leftColumnWidth = AppSettings.DefaultLeftColumnWidth;

    /// <summary>Width of the right column (SH-09, CR-10); saved once a resize ends.</summary>
    [ObservableProperty]
    private double _rightColumnWidth = AppSettings.DefaultRightColumnWidth;

    // The project folder the open document tabs belong to, and the store whose saved tabs were restored (SH-18).
    private string? _layoutFolder;

    private DocumentStore? _layoutRestoredFor;

    private bool _batchingSettings;

    [ObservableProperty]
    private PanelTabViewModel? _selectedNavTab;

    /// <summary>"✓ Saved 10:42" in the status bar after the last successful save (SH-13); null before.</summary>
    [ObservableProperty]
    private string? _savedText;

    /// <summary>Status bar (SH-13): the cursor's position on the drawing, from the document under it; null off a drawing.</summary>
    [ObservableProperty]
    private string? _cursorStatus;

    [ObservableProperty]
    private bool _isGridEnabled = true;

    [ObservableProperty]
    private bool _isSnapEnabled = true;

    [ObservableProperty]
    private bool _isOrthoEnabled;

    /// <summary>The grid is drawn (SR-VIEW-10), independent of snapping to it (CV-04).</summary>
    [ObservableProperty]
    private bool _isGridVisible = true;

    /// <summary>DRC markers are shown on drawing items (SR-CHECK-03, SR-VIEW-11).</summary>
    [ObservableProperty]
    private bool _isMarkersVisible = true;

    /// <summary>The active page's zoom (SH-13); null when no page is active.</summary>
    [ObservableProperty]
    private string? _zoomStatus;

    /// <summary>What the pointer snaps to (SC-STAT-02).</summary>
    [ObservableProperty]
    private string? _snapStatus;

    /// <summary>The active page's grid step (SH-13).</summary>
    [ObservableProperty]
    private string _gridStatus = GridStatusText(2.5);

    [ObservableProperty]
    private AppTheme _theme = AppTheme.System;

    [ObservableProperty]
    private string _language = "en";

    /// <summary>ST-02 *Interface size* in percent; the whole window is drawn at this scale.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UiScaleFactor))]
    private int _uiScale = 100;

    /// <summary>ST-03 *Prompt near the cursor* (the shell's: the on-canvas command input, SH-14).</summary>
    [ObservableProperty]
    private bool _promptNearCursor = true;

    [ObservableProperty]
    private string? _languageChangeNotice;

    private static System.Text.CompositeFormat ContributionFailedFormat => System.Text.CompositeFormat.Parse(Strings.ContributionFailed);

    private readonly IReadOnlyList<DocumentType> _documentTypes;

    /// <summary>The app's libraries (LB-02): sources, the live catalog every project reads, their changes.</summary>
    public ILibraryService Library { get; }

    public MainWindowViewModel()
        : this(new AppSettingsStore())
    {
    }

    private MainWindowViewModel(AppSettingsStore settingsStore)
        : this(settingsStore, libraryService: new LibraryService(settingsStore))
    {
    }

    public MainWindowViewModel(
        AppSettingsStore settingsStore,
        IProjectDialogService? projectDialogs = null,
        IPartCatalog? library = null,
        IEnumerable<IDcadPlugin>? plugins = null,
        IDialogService? dialogs = null,
        ILibraryService? libraryService = null)
    {
        // The app's libraries (LB-02); a shell made with one catalog (tests) gets a fixed, read-only service over it.
        Library = libraryService ?? new FixedLibraryService(library ?? InMemoryPartCatalog.Empty);
        _settingsStore = settingsStore;
        _dialogs = dialogs ?? new AvaloniaDialogService(settingsStore);
        _projectDialogs = projectDialogs ?? new AvaloniaProjectDialogService(settingsStore);
        Session = new ProjectSessionViewModel(_projectDialogs, settingsStore, library: Library.Catalog) { ResolveOtherDocumentsAsync = ResolveUnsavedDocumentsAsync, LibraryFrames = () => Library.PlotFrames };
        Session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
            {
                NewSheetCommand.NotifyCanExecuteChanged();
                OnProjectChanged();
            }

            // The store is set before the folder (ProjectSessionViewModel.OpenDocument), which then announces the project
            // name: the tabs restored here belong to the folder just opened (once per opened project, so a reopened
            // same folder restores too); a folder change alone (Save As) keeps the tabs as they are.
            if (e.PropertyName is nameof(ProjectSessionViewModel.ProjectFolder) or nameof(ProjectSessionViewModel.ProjectName))
            {
                RestoreProjectLayout();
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
            else if (e.PropertyName == nameof(ProjectSessionViewModel.UndoDescription))
            {
                OnPropertyChanged(nameof(UndoTooltip));
            }

            if (e.PropertyName == nameof(ProjectSessionViewModel.CanRedo))
            {
                RedoCommand.NotifyCanExecuteChanged();
            }
            else if (e.PropertyName == nameof(ProjectSessionViewModel.RedoDescription))
            {
                OnPropertyChanged(nameof(RedoTooltip));
            }
        };

        CommandLine = new CommandLineViewModel(Session, this);
        Session.PropertyChanged += (_, e) =>
        {
            // A project that cannot be opened or recovered, a failed autosave. A failed save says so when it ends.
            if (e.PropertyName == nameof(ProjectSessionViewModel.LastError) && !Session.IsSaving && Session.LastError is { } error)
            {
                CommandLine.ReportFromApp(error, MessageSeverity.Error);
            }
        };
        History = new HistoryViewModel(Session, CommandLine.Invoke);

        // UI contributions (M5-T13): the app's own views and the basic DRC register like any plugin would.
        _host = new UiHost(Session, Selection, CommandLine, this, Library, new Settings.AppModuleSettings(_settingsStore));
        CommandLine.Log.EntityClicked += (_, entity) => ShowEntity(entity);
        Plugins = PluginRegistry.Build([.. BundledModules.Create(_settingsStore, this), .. plugins ?? []]);
        Selection.PluginKinds = kind => Plugins.EntityKinds.FirstOrDefault(e => e.Kind == kind);
        _host.PartSections = [.. Plugins.PartSections.OrderBy(s => s.Order)];
        _host.ReportRenderers = [new Dcad.Sdk.Reports.CsvReportRenderer(), .. Plugins.ReportRenderers];
        CommandLine.RegisterContributions(Plugins.Commands, _host);
        AttachContributions();
        Properties = new PropertiesViewModel(Session, Selection, _host, Plugins.PropertySections, Plugins.PropertyEditors);
        Drc = new DrcPanelViewModel(_host, Plugins.DrcRules);
        // Shell regions (docs/ui SH-08, SH-09, SH-12, SH-16): the left column's navigators, the right column's
        // Properties, the Output panel and the toast; the dock only holds the document tabs. Plugin panels become tabs
        // of the left column (Left), of the right column (Right) or of Output (Bottom).
        PanelTabViewModel PluginTab(Dcad.Sdk.Ui.IPanelContribution p) =>
            new(DcadDockFactory.PanelPrefix + p.Id, p.Title, "widgets", () => ContentOrError(p.Title, () => p.CreateContent(_host)));
        // The active workspace's navigation tabs (REP-14, in its order; the content is created when first shown, behind
        // the contribution fault barrier), then the other tabs of that workspace or of every workspace by Order (a plugin
        // cannot add to a module's list), then plugin panels placed Left; panels placed Right are tabs of the right
        // column (CR-10, D-64).
        var workspaceTabs = Plugins.Workspaces.FirstOrDefault(w => string.Equals(w.Id, ActiveWorkspace, StringComparison.OrdinalIgnoreCase))?.NavigationTabs ?? [];
        var navigation = Plugins.NavigationTabs.ToDictionary(n => n.Id, StringComparer.Ordinal);
        PanelTabViewModel NavigationTab(INavigationTabContribution n) =>
            new(n.Id, n.Title, n.Icon, () => ContentOrError(n.Title, () => n.CreateContent(_host)));
        NavTabs =
        [
            .. workspaceTabs.Select(id => navigation[id]).Select(NavigationTab),
            .. Plugins.NavigationTabs
                .Where(n => !workspaceTabs.Contains(n.Id)
                    && (n.Workspace == UiScopes.AllWorkspaces || string.Equals(n.Workspace, ActiveWorkspace, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(n => n.Order)
                .Select(NavigationTab),
            .. Plugins.Panels.Where(p => p.Placement == Dcad.Sdk.Ui.PanelPlacement.Left).Select(PluginTab),
        ];
        RightTabs = [.. Plugins.Panels.Where(p => p.Placement == Dcad.Sdk.Ui.PanelPlacement.Right).Select(PluginTab)];
        SelectedNavTab = NavTabs[0];
        Output = new OutputViewModel(CommandLine, Drc, [.. Plugins.Panels.Where(p => p.Placement == Dcad.Sdk.Ui.PanelPlacement.Bottom).Select(PluginTab)]);
        Output.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(OutputViewModel.IsOpen))
            {
                OnPropertyChanged(nameof(Output)); // View ▸ Output on the ribbon follows the panel
            }

            if (e.PropertyName is nameof(OutputViewModel.IsOpen) or nameof(OutputViewModel.IsPinned))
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
        // Every document tab is a document kind's (ADR 0016; the M5 view contribution merged into it in U2.5).
        _documentTypes =
        [
            .. Plugins.DocumentKinds.Select(k => new DocumentType(
                k.Id, k.Title, k.IsPerItem, k.OpenOnStart, k.CreateContent, k.StatusFields, k.ListDocuments, k.StatusText, k.UsesWholeWidth, k.ClosesWithProject, k.RibbonTabs)),
        ];
        ViewMenuItems = [.. _documentTypes.Where(v => !v.IsPerItem).Select(v => new ContributionMenuItem(v.Title, v.Id))];
        // Only commands that can run in the active workspace (SH-25): a menu item for another workspace's command would
        // only report "Unknown command".
        var visibleCommands = CommandLine.Registry.VisibleCommands.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        ToolsMenuItems = [.. Plugins.Commands.Where(c => c.MenuHeader is not null && visibleCommands.Contains(c.Name))
            .Select(c => new ContributionMenuItem(c.MenuHeader!, c.Name))];
        // No project is open yet: the Welcome page comes first and in front (SH-19).
        Welcome = new WelcomeViewModel(Session);
        ShowWelcomePage();
        foreach (var view in _documentTypes.Where(v => v.OpenOnStart && !v.IsPerItem))
        {
            OpenView(view.Id, key: null, activate: false);
        }

        _factory.DockableClosed += (_, e) => OnDocumentClosed(e.Dockable);
        _factory.DockableClosing += OnDocumentClosing;
        _factory.ContentCreated += (_, dockable) =>
        {
            if (_host.ActiveDocument is { } active && ReferenceEquals(OpenDocument(active), dockable))
            {
                FollowActiveEditing();
            }
        };
        _factory.ActiveDockableChanged += (_, e) => OnDocumentActivated(e.Dockable);
        _factory.FocusedDockableChanged += (_, e) => OnDocumentActivated(e.Dockable);

        var settings = _settingsStore.Load();
        CadCommandTyping = settings.CadCommandTyping;
        _commandLine = settings.CommandLine;
        _settingsStore.Saved += (_, saved) =>
        {
            CadCommandTyping = saved.CadCommandTyping;
            _commandLine = saved.CommandLine;
            if (CommandInput is { } input)
            {
                input.AsksInDialog = !UsesCommandInput;
            }
        };
        Theme = settings.Theme;
        Language = settings.Language;
        IsProjectPaneVisible = settings.ShowProjectPane;
        IsPropertiesPaneVisible = settings.ShowPropertiesPane;
        Output.IsOpen = settings.OutputOpen;
        Output.IsPinned = settings.OutputPinned;
        if (CommandLine.Log.Lines.Any(line => line.IsError))
        {
            Output.Show(OutputViewModel.OutputTabId); // reported before the panel existed, or closed again by the line above
        }

        IsGridEnabled = settings.GridEnabled;
        IsSnapEnabled = settings.SnapEnabled;
        IsOrthoEnabled = settings.OrthoEnabled;
        IsGridVisible = settings.ShowGrid;
        IsMarkersVisible = settings.ShowMarkers;
        UiScale = Math.Clamp(settings.UiScale / 10 * 10, 90, 150);
        PromptNearCursor = settings.PromptNearCursor;
        _host.DrawingModes = CurrentDrawingModes; // a saved value equal to the default raised no change
        LeftColumnWidth = settings.LeftColumnWidth;
        RightColumnWidth = settings.RightColumnWidth;
        if (NavTabs.FirstOrDefault(t => t.Id == settings.ActiveNavigationTab) is { } savedTab)
        {
            SelectedNavTab = savedTab;
        }

        WindowPlacement = (settings.MainWindow, settings.MainWindowMaximized);
        Ribbon = new RibbonViewModel(Plugins.Ribbons, ActiveWorkspace, RibbonBindings.For(this), this);
        Ribbon.IsCollapsed = settings.RibbonCollapsed;
        Ribbon.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(RibbonViewModel.IsCollapsed))
            {
                SaveSettings();
            }
        };
        ReportRibbonErrors();
        Selection.Changed += (_, _) => Ribbon.SetContext(SelectedKinds());
        _ribbonItemsByCommand = RibbonItemsByCommand();
        UpdateDocumentChrome(); // the running tool is marked on the ribbon, which exists only now
        CommandInput = new CommandInputViewModel(CommandLine, name => _ribbonItemsByCommand.GetValueOrDefault(name)?.Label) { AsksInDialog = !UsesCommandInput };
        Palette = new CommandPaletteViewModel(
            Ribbon,
            CommandLine,
            ViewMenuItems.Select(v => (v.Header, (System.Windows.Input.ICommand)new RelayCommand(() => OpenView(v.Key)))));
        Backstage = new BackstageViewModel(Session, name => CommandLine.Invoke(name));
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

    /// <summary>The active workspace's ribbon, from the modules', plugins' and shell's contributions (REP-12).</summary>
    public RibbonViewModel Ribbon { get; }

    /// <summary>The on-canvas command input (SH-14).</summary>
    public CommandInputViewModel CommandInput { get; }

    /// <summary>The File backstage (SH-07).</summary>
    public BackstageViewModel Backstage { get; }

    /// <summary>The Help sheets: keyboard shortcuts, command reference, about (SH-17, SH-HELP-*).</summary>
    public HelpSheetViewModel Help { get; }

    /// <summary>The Welcome page's content (SH-19), kept for the shell's life so reopening it shows the same page.</summary>
    public WelcomeViewModel Welcome { get; }

    /// <summary>Whether the Welcome page's tab is open.</summary>
    public bool IsWelcomePageOpen => _welcomeTab is not null;

    /// <summary>Help ▸ Welcome page (SH-HELP-05): shows the Welcome page, opening its tab again if it was closed. It
    /// is not a document of the project, so while it is in front there is no active document (as for any shell tab).</summary>
    [RelayCommand]
    private void ShowWelcomePage()
    {
        if (_welcomeTab is { } open)
        {
            _factory.Activate(open);
            return;
        }

        _welcomeTab = _factory.AddViewDocument(WelcomeDocumentId, Strings.WelcomeTitle, () => new Views.WelcomeView { DataContext = Welcome }, activate: true);
        OnPropertyChanged(nameof(IsWelcomePageOpen));
    }

    private void CloseWelcomePage()
    {
        if (_welcomeTab is { } open)
        {
            _factory.CloseDockable(open);
        }
    }

    /// <summary>Ctrl+9, Ctrl+8, Ctrl+7, Ctrl+0, Ctrl+ +/- (SH-17, CV-01, CV-02): an option of ZOOM on the active page.</summary>
    [RelayCommand]
    private void Zoom(string option) => CommandLine.Invoke($"ZOOM {option}");

    /// <summary>F9 (SH-17): run DRC.</summary>
    [RelayCommand]
    private void RunDrc() => CommandLine.Invoke("DRC");

    /// <summary>The status bar's DRC field (SH-13): the DRC tab.</summary>
    [RelayCommand]
    private void ShowDrcTab() => Output.ShowForUser(OutputViewModel.DrcTabId);

    void IShellViews.ShowCursorStatus(string? text) => CursorStatus = text;

    void IShellViews.ShowToolOptions(Func<object>? content)
    {
        _toolOptionsFactory = content;
        _toolOptions = null;
        OnPropertyChanged(nameof(HasToolOptions));
        OnPropertyChanged(nameof(ToolOptions));
        OnPropertyChanged(nameof(PropsTabLabel));
        if (content is not null)
        {
            IsHistoryTabSelected = false;
        }
    }

    /// <summary>A tool with options runs: the panel's first tab is its Tool tab (SH-09).</summary>
    public bool HasToolOptions => _toolOptionsFactory is not null;

    public object? ToolOptions => _toolOptions ??= _toolOptionsFactory is { } create ? ContentOrError(Strings.PropertiesTabTool, create) : null;

    public string PropsTabLabel => HasToolOptions ? Strings.PropertiesTabTool : Strings.PropertiesTabProps;

    private Func<object>? _toolOptionsFactory;
    private object? _toolOptions;

    void IShellViews.ShowNavigationTab(string tabId)
    {
        if (NavTabs.FirstOrDefault(t => t.Id == tabId) is { } tab)
        {
            SelectNavTab(tab);
        }
        else if (Output.Tabs.FirstOrDefault(t => t.Id == DcadDockFactory.PanelPrefix + tabId) is { } output)
        {
            Output.Show(output.Id); // a panel placed Bottom: its Output tab (DP-G3 Find results)
        }
    }

    void IShellViews.ShowSnapStatus(string? text) => SnapStatus = text;

    void IShellViews.ShowZoomStatus(string? text) => ZoomStatus = text;

    void IShellViews.ShowGridStatus(double stepMm) => GridStatus = GridStatusText(stepMm);

    /// <summary>CR-20: the tool a module says runs on the active document; the ribbon shows it pressed.</summary>
    void IShellViews.ShowActiveTool(string? commandName)
    {
        if (!string.Equals(_activeTool, commandName, StringComparison.OrdinalIgnoreCase))
        {
            _activeTool = commandName;
            UpdateActiveTool();
        }
    }

    private static string GridStatusText(double stepMm) =>
        Strings.StatusGridSize.Replace("{0}", stepMm.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

    /// <summary>Ctrl+E (SH-17): show the Properties of the selection, docking the right column.</summary>
    [RelayCommand]
    private void ShowProperties()
    {
        HoldForWholeWidth(left: _wholeWidthHoldsLeft, right: false);
        IsPropertiesPaneVisible = true;
        IsHistoryTabSelected = false;
        SelectedRightTab = null;
    }

    /// <summary>The Props tab of the Properties panel (SH-09).</summary>
    [RelayCommand]
    private void ShowPropsTab()
    {
        IsHistoryTabSelected = false;
        SelectedRightTab = null;
    }

    /// <summary>The History tab of the Properties panel (SH-29).</summary>
    [RelayCommand]
    private void ShowHistoryTab()
    {
        IsHistoryTabSelected = true;
        SelectedRightTab = null;
    }

    partial void OnIsHistoryTabSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowsPropsTab));
        OnPropertyChanged(nameof(ShowsHistoryTab));
        UpdateHistoryShown();
    }

    partial void OnIsRightColumnSlidOutChanged(bool value) => UpdateHistoryShown();

    /// <summary>The History rows are only kept up to date on screen: the tab, in a shown right column.</summary>
    private void UpdateHistoryShown() => History.IsShown = IsHistoryTabSelected && SelectedRightTab is null && ShowsRightColumn;

    /// <summary>The command palette (SH-15).</summary>
    public CommandPaletteViewModel Palette { get; }

    /// <summary>Navigation tabs of the left column (SH-08): the workspace's navigators, then plugin panels placed Left.</summary>
    public IReadOnlyList<PanelTabViewModel> NavTabs { get; }

    /// <summary>The Output panel (SH-12) with the command line, DRC, find results and command history tabs.</summary>
    public OutputViewModel Output { get; }

    /// <summary>The toast over the drawing (SH-16).</summary>
    public ToastViewModel Toast { get; } = new();

    /// <summary>Plugin panels placed Right (SH-26, CR-10): tabs of the right column beside Props and History.</summary>
    public IReadOnlyList<PanelTabViewModel> RightTabs { get; }

    /// <summary>The right column's plugin tab in front, or null for Properties / History.</summary>
    [ObservableProperty]
    private PanelTabViewModel? _selectedRightTab;

    partial void OnSelectedRightTabChanged(PanelTabViewModel? oldValue, PanelTabViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }

        OnPropertyChanged(nameof(ShowsPropertiesContent));
        OnPropertyChanged(nameof(ShowsPropsTab));
        OnPropertyChanged(nameof(ShowsHistoryTab));
        UpdateHistoryShown();
    }

    /// <summary>The right column shows Properties or History, not a plugin tab.</summary>
    public bool ShowsPropertiesContent => SelectedRightTab is null;

    /// <summary>The Props (or Tool) tab of the right column is in front.</summary>
    public bool ShowsPropsTab => SelectedRightTab is null && !IsHistoryTabSelected;

    /// <summary>The History tab of the right column is in front.</summary>
    public bool ShowsHistoryTab => SelectedRightTab is null && IsHistoryTabSelected;

    /// <summary>A plugin tab of the right column clicked: in front, the column shown (slid out when collapsed).</summary>
    [RelayCommand]
    private void ShowRightTab(PanelTabViewModel tab)
    {
        SelectedRightTab = tab;
        IsRightColumnSlidOut = !IsRightDocked;
    }

    /// <summary>Whether the right column is on screen, docked or over the drawing.</summary>
    public bool ShowsRightColumn => IsRightDocked || IsRightColumnSlidOut;

    /// <summary>The right column takes its place beside the documents: shown, and not held back by a whole-width document
    /// (D-69).</summary>
    public bool IsRightDocked => IsPropertiesPaneVisible && !_wholeWidthHoldsRight;

    /// <summary>The body grid column the right column starts in: its own, or the documents' while it lies over them.</summary>
    public int RightColumnStart => IsRightColumnSlidOut ? 1 : 2;

    public int RightColumnSpan => IsRightColumnSlidOut ? 2 : 1;

    /// <summary>The collapsed right column's strip clicked: Properties slides out over the drawing.</summary>
    [RelayCommand]
    private void SlideOutProperties()
    {
        SelectedRightTab = null;
        IsRightColumnSlidOut = !IsRightDocked;
    }

    /// <summary>The pin of a slid-out right column: it stays docked, also after a focus mode it was pinned in.</summary>
    [RelayCommand]
    private void PinRightColumn()
    {
        if (_beforeFocusMode is { } before)
        {
            _beforeFocusMode = before with { Properties = true };
        }

        HoldForWholeWidth(left: _wholeWidthHoldsLeft, right: false);
        IsPropertiesPaneVisible = true;
    }

    /// <summary>The right column's collapse button and View ▸ Properties (SH-VIEW-02); a slid-out one just goes away.</summary>
    [RelayCommand]
    private void ToggleRightColumn()
    {
        if (IsRightColumnSlidOut)
        {
            IsRightColumnSlidOut = false;
        }
        else if (_wholeWidthHoldsRight && IsPropertiesPaneVisible)
        {
            HoldForWholeWidth(left: _wholeWidthHoldsLeft, right: false); // shown again beside the whole-width document
        }
        else
        {
            IsPropertiesPaneVisible = !IsPropertiesPaneVisible;
        }
    }

    /// <summary>Status bar (SH-13): the drawing aids are shown while the active document's kind lists them.</summary>
    public bool ShowsGridField => _statusFields.Contains(GridField, StringComparer.OrdinalIgnoreCase);

    public bool ShowsSnapField => _statusFields.Contains(SnapField, StringComparer.OrdinalIgnoreCase);

    public bool ShowsOrthoField => _statusFields.Contains(OrthoField, StringComparer.OrdinalIgnoreCase);

    /// <summary>Title bar (SH-02): project name with the unsaved marker, or the app name.</summary>
    public string ProjectTitle => Session.Store is null ? "DCAD One" : $"{Session.ProjectName}{(Session.IsDirty ? "*" : string.Empty)}";

    /// <summary>Title bar (SH-02): the active document's tab title (a page: "2 Lights"), or null - then the title bar
    /// shows no " — " separator after the project name (the Welcome page in front, no document open).</summary>
    public string? DocumentTitle =>
        _host.ActiveDocument is { } active && OpenDocument(active) is { Title: { Length: > 0 } title } ? title : null;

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

    /// <summary>Status bar (CR-48): the newest revision, and whether the project has changed since.</summary>
    public global::Dcad.App.Output.RevisionWatch Revision { get; } = new();

    /// <summary>Status bar (SH-13): the active document's field from its kind (<see cref="IDocumentKind.StatusText"/>,
    /// a page's "Page 2/5"), or empty.</summary>
    public string PageStatus
    {
        get
        {
            if (Session.Store is { } open && _host.ActiveDocument is { } active
                && _documentTypes.FirstOrDefault(t => t.Id == active.Kind)?.StatusText is { } status)
            {
                return FromContribution(active.Kind, () => status(open.Current, active.Key)) ?? string.Empty;
            }

            return string.Empty;
        }
    }

    /// <summary>The window's scale from <see cref="UiScale"/>.</summary>
    public double UiScaleFactor => UiScale / 100.0;

    /// <summary>The Settings pages may change the UI language, which applies at the next start (ST-01).</summary>
    public void ChooseLanguage(string cultureCode) => SetLanguage(cultureCode);

    partial void OnUiScaleChanged(int value) => SaveSettings();

    partial void OnPromptNearCursorChanged(bool value)
    {
        CommandInput.ShowsPrompt = value;
        SaveSettings();
    }

    /// <summary>UI language code shown at the end of the status bar.</summary>
    public string LanguageCode => Language.ToUpperInvariant();

    private void SelectNavTab(PanelTabViewModel tab)
    {
        SelectedNavTab = tab;
        IsProjectPaneVisible = true;
    }

    /// <summary>Whether the left column is on screen, docked or over the drawing.</summary>
    public bool ShowsLeftColumn => IsLeftDocked || IsLeftColumnSlidOut;

    /// <summary>The left column takes its place beside the documents: shown, and not held back by a whole-width document
    /// (D-69).</summary>
    public bool IsLeftDocked => IsProjectPaneVisible && !_wholeWidthHoldsLeft;

    /// <summary>The body grid columns the left column takes: its own, or also the documents' while it lies over them.</summary>
    public int LeftColumnSpan => IsLeftColumnSlidOut ? 2 : 1;

    /// <summary>A tab of the left column, or an icon of its collapsed strip, clicked (SH-08): shows that tab; a collapsed
    /// column slides out over the drawing rather than taking space from it.</summary>
    [RelayCommand]
    private void ShowNavTab(PanelTabViewModel tab)
    {
        SelectedNavTab = tab;
        IsLeftColumnSlidOut = !IsLeftDocked;
    }

    /// <summary>The pin of a slid-out left column: it stays, docked (SH-08), also after a focus mode it was pinned in.</summary>
    [RelayCommand]
    private void PinLeftColumn()
    {
        if (_beforeFocusMode is { } before)
        {
            _beforeFocusMode = before with { LeftColumn = true };
        }

        HoldForWholeWidth(left: false, right: _wholeWidthHoldsRight);
        IsProjectPaneVisible = true;
    }

    /// <summary>The drawing was clicked: a slid-out column goes away (a pinned one is docked, not slid out).</summary>
    public void HideSlidOutColumns()
    {
        IsLeftColumnSlidOut = false;
        IsRightColumnSlidOut = false;
    }

    /// <summary>A column lies over the drawing.</summary>
    public bool IsAColumnSlidOut => IsLeftColumnSlidOut || IsRightColumnSlidOut;

    /// <summary>Ctrl+B (SH-08): collapses or expands the column; a slid-out one just goes away.</summary>
    [RelayCommand]
    private void ToggleLeftColumn()
    {
        if (IsLeftColumnSlidOut)
        {
            IsLeftColumnSlidOut = false;
        }
        else if (_wholeWidthHoldsLeft && IsProjectPaneVisible)
        {
            HoldForWholeWidth(left: false, right: _wholeWidthHoldsRight); // shown again beside the whole-width document
        }
        else
        {
            IsProjectPaneVisible = !IsProjectPaneVisible;
        }
    }

    /// <summary>Ctrl+1 / 2 / 3 (SH-08): the left column's first, second, third tab (shown if the column was collapsed).</summary>
    [RelayCommand]
    private void SelectNavTabAt(string position)
    {
        if (int.TryParse(position, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
            && n >= 1 && n <= NavTabs.Count)
        {
            SelectNavTab(NavTabs[n - 1]);
        }
    }

    /// <summary>Ctrl+Tab / Ctrl+Shift+Tab (SH-10): the next / previous document tab, in tab order, wrapping around.</summary>
    public void CycleDocument(int step)
    {
        var tabs = _factory.DocumentTabs;
        if (tabs.Count < 2)
        {
            return;
        }

        // No tab in front (or it is not in the list): forward starts at the first tab, backward at the last.
        var index = -1;
        for (var i = 0; i < tabs.Count; i++)
        {
            if (ReferenceEquals(tabs[i], _factory.FrontDocument))
            {
                index = i;
                break;
            }
        }

        if (index < 0 && step < 0)
        {
            index = 0;
        }

        _factory.Activate(tabs[((index + step) % tabs.Count + tabs.Count) % tabs.Count]);
    }

    /// <summary>Ctrl+F4 (SH-10): closes the document tab in front.</summary>
    [RelayCommand]
    private void CloseFrontDocument()
    {
        if (_factory.FrontDocument is { CanClose: true } front)
        {
            _factory.CloseDockable(front);
        }
    }

    /// <summary>View ▸ Reset layout (SH-18): the regions as SH-01 defines them - navigators left, Properties right,
    /// Output collapsed, ribbon expanded, not in focus mode or full screen.</summary>
    [RelayCommand]
    private void ResetLayout() => SaveSettingsOnce(() =>
    {
        _beforeFocusMode = null;
        IsFocusMode = false;
        IsFullScreen = false;
        LeftColumnWidth = AppSettings.DefaultLeftColumnWidth;
        RightColumnWidth = AppSettings.DefaultRightColumnWidth;
        IsProjectPaneVisible = true;
        IsPropertiesPaneVisible = true;
        IsHistoryTabSelected = false;
        SelectedRightTab = null;
        Output.IsOpen = false;
        Output.IsPinned = false;
        Ribbon.IsCollapsed = false;
    });

    [RelayCommand]
    private void ToggleFocusMode() => IsFocusMode = !IsFocusMode;

    [RelayCommand]
    private void ToggleFullScreen() => IsFullScreen = !IsFullScreen;

    /// <summary>Focus mode is not stored: while it is on, the settings keep the layout it will restore (so quitting in
    /// focus mode does not start the next session with both columns and Output hidden).</summary>
    partial void OnIsFocusModeChanged(bool value) => SaveSettingsOnce(() =>
    {
        HideSlidOutColumns();
        if (value)
        {
            _beforeFocusMode = (Ribbon.IsCollapsed, IsProjectPaneVisible, IsPropertiesPaneVisible, Output.StaysOpen);
            Ribbon.IsCollapsed = true;
            IsProjectPaneVisible = false;
            IsPropertiesPaneVisible = false;
            Output.IsOpen = false;
        }
        else if (_beforeFocusMode is { } before)
        {
            _beforeFocusMode = null;
            Ribbon.IsCollapsed = before.RibbonCollapsed;
            IsProjectPaneVisible = before.LeftColumn;
            IsPropertiesPaneVisible = before.Properties;
            Output.IsOpen = before.Output;
        }
    });

    /// <summary>Runs several layout changes and writes the settings file once at the end, not once per change.</summary>
    private void SaveSettingsOnce(Action changes)
    {
        var outer = !_batchingSettings;
        _batchingSettings = true;
        try
        {
            changes();
        }
        finally
        {
            if (outer)
            {
                _batchingSettings = false;
            }
        }

        if (outer)
        {
            SaveSettings();
        }
    }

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

        SaveSettings();
    }

    /// <summary>The window's last normal bounds and whether it was maximized, as saved (SH-18).</summary>
    public (DialogBounds? Bounds, bool Maximized) WindowPlacement { get; private set; }

    /// <summary>Saves a column's width once the user finished resizing it (not on every pixel of the drag).</summary>
    public void SaveLayout() => SaveSettings();

    /// <summary>The window closes: its bounds and the open project's tabs are kept for the next start (SH-18).</summary>
    public void SaveOnClose(DialogBounds? normalBounds, bool maximized)
    {
        SaveProjectLayout();
        WindowPlacement = (normalBounds ?? WindowPlacement.Bounds, maximized);
        _settingsStore.TryUpdate(current => current with { MainWindow = WindowPlacement.Bounds, MainWindowMaximized = maximized });
    }

    private string? ViewStateOf(DocumentRef document) =>
        Plugins.DocumentKinds.FirstOrDefault(k => k.Id == document.Kind) is { } kind
            ? FromContribution(kind.Id, () => kind.ViewStateOf(_host, document.Key))
            : null;

    /// <summary>Remembers the document tabs of the project they belong to, in tab order, and the one in front; only for
    /// projects in the recent list, so the settings never grow without bound.</summary>
    private void SaveProjectLayout()
    {
        if (_layoutFolder is not { } folder)
        {
            return;
        }

        OpenDocument Of(DocumentRef d) => new(d.Kind, d.Key, ViewStateOf(d));
        // The main window's tabs in order, then any floated out of it (they open docked next time).
        var mainTabs = _factory.DocumentTabs;
        var tabs = mainTabs.Where(_openDocuments.ContainsKey).Concat(_openDocuments.Keys.Except(mainTabs)).Select(t => Of(_openDocuments[t])).ToList();
        var active = _host.ActiveDocument is { } a && _openDocuments.ContainsValue(a) ? Of(a) : null;
        _settingsStore.TryUpdate(current =>
        {
            var keep = current.RecentProjects.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var layouts = current.ProjectTabs.Where(p => keep.Contains(p.Key) && !string.Equals(p.Key, folder, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
            layouts[folder] = new ProjectTabSet(tabs, active);
            return current with { ProjectTabs = layouts };
        });
    }

    /// <summary>A project opened from a folder: its document tabs are those of last time, in that order (those whose item
    /// still exists; other tabs close, whether opened by default or left by the previous project), and the one that was
    /// in front comes to the front. When none of them exists any more, the tabs stay as they opened.</summary>
    private void RestoreProjectLayout()
    {
        if (Session.Store is not { } store || ReferenceEquals(_layoutRestoredFor, store))
        {
            _layoutFolder = Session.ProjectFolder; // the same project saved elsewhere (Save As): its tabs stay
            return;
        }

        _layoutRestoredFor = store;
        _layoutFolder = Session.ProjectFolder;
        if (_layoutFolder is null || _settingsStore.Load().ProjectTabs.GetValueOrDefault(_layoutFolder) is not { } layout)
        {
            return;
        }

        var existing = layout.Documents.Where(Exists).ToList();
        var wanted = existing.Select(d => new DocumentRef(d.Kind, d.Key)).ToList();
        if (wanted.Count == 0 && layout.Documents.Count > 0)
        {
            return;
        }

        foreach (var document in existing)
        {
            if (document.View is { } view && Plugins.DocumentKinds.FirstOrDefault(k => k.Id == document.Kind) is { } kind)
            {
                FromContribution(kind.Id, () =>
                {
                    kind.RestoreViewState(_host, document.Key, view);
                    return kind;
                });
            }

            OpenView(document.Kind, document.Key, activate: false);
        }

        foreach (var tab in _openDocuments.Where(d => !wanted.Contains(d.Value)).Select(d => d.Key).ToList())
        {
            _factory.CloseDockable(tab);
        }

        var front = layout.Active is { } active && Exists(active) ? new DocumentRef(active.Kind, active.Key) : _host.ActiveDocument;
        _factory.ArrangeDocuments(wanted.Select(OpenDocument).OfType<IDockable>());
        if (front is not null)
        {
            OpenView(front.Kind, front.Key);
        }

        bool Exists(OpenDocument document) =>
            _documentTypes.FirstOrDefault(t => t.Id == document.Kind) is { } type
            && (!type.IsPerItem || (document.Key is not null
                && (FromContribution(type.Id, () => type.ListDocuments(store.Current)) ?? []).Any(e => e.Key == document.Key)));
    }

    partial void OnLanguageChanged(string value) => OnPropertyChanged(nameof(LanguageCode));

    /// <summary>The status fields of the active document's kind (SH-13) and the running tool on the ribbon.</summary>
    private void UpdateDocumentChrome()
    {
        var type = _host.ActiveDocument is { } document ? _documentTypes.FirstOrDefault(t => t.Id == document.Kind) : null;
        _statusFields = type?.StatusFields ?? [];
        ApplyWholeWidth(type?.UsesWholeWidth == true);
        Ribbon?.KeepTabs(type?.RibbonTabs); // D-91
        OnPropertyChanged(nameof(ShowsGridField));
        OnPropertyChanged(nameof(ShowsSnapField));
        OnPropertyChanged(nameof(ShowsOrthoField));
        UpdateActiveTool();
    }

    private bool _wholeWidthActive;
    private bool _wholeWidthHoldsLeft;
    private bool _wholeWidthHoldsRight;

    /// <summary>
    /// D-69: while a whole-width document is active both columns are held back to their strips. The hold sits on top of
    /// the columns' own state and never changes it: what the user chose (what is saved, what focus mode keeps) stays as
    /// it was. Docking a column while the document is active (pin, Ctrl+B, Ctrl+E) lifts its hold.
    /// </summary>
    private void ApplyWholeWidth(bool wholeWidth)
    {
        if (wholeWidth != _wholeWidthActive)
        {
            _wholeWidthActive = wholeWidth;
            HoldForWholeWidth(wholeWidth, wholeWidth);
        }
    }

    private void HoldForWholeWidth(bool left, bool right)
    {
        _wholeWidthHoldsLeft = left;
        _wholeWidthHoldsRight = right;
        IsLeftColumnSlidOut = false;
        IsRightColumnSlidOut = false;
        OnPropertyChanged(nameof(IsLeftDocked));
        OnPropertyChanged(nameof(IsRightDocked));
        OnPropertyChanged(nameof(ShowsLeftColumn));
        OnPropertyChanged(nameof(ShowsRightColumn));
        UpdateHistoryShown();
    }

    /// <summary>The running tool is pressed on the ribbon (SH-05; D-65: there is no tool strip): the command waiting for an
    /// answer, else the tool the active document runs (CR-20) - a command that put a tool in hand has ended by then.</summary>
    private void UpdateActiveTool() => Ribbon?.SetActiveCommand(CommandLine.ActiveCommandName ?? _activeTool);

    private string? _activeTool;

    /// <summary>The start-up checks of the contributed ribbon (REP-12): a broken item (a command that cannot be typed in
    /// its workspace, an unknown state, a missing label) is reported on the command line, not fatal - its button just
    /// does nothing useful, as a plugin's bug must not stop the app.</summary>
    private void ReportRibbonErrors()
    {
        var errors = RibbonValidation.Validate(
            Plugins.Ribbons,
            (command, workspace) => CommandLine.Registry.CanType(command, workspace),
            RibbonBindings.States.Contains,
            RibbonViewModel.Languages);
        foreach (var error in errors)
        {
            CommandLine.Report(error, MessageSeverity.Warning);
        }
    }

    /// <summary>The first ribbon item running each typed command (WIRE → the Insert tab's Wire), for the command
    /// input's suggestions; built once, the ribbon does not change.</summary>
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

        // D-84: a module's contextual tab may follow the active document's kind (the part editor's Draw tab).
        if (_host.ActiveDocument is { } document)
        {
            kinds.Add(RibbonContexts.Document(document.Kind));
        }

        return kinds;
    }

    /// <summary>Save feedback (SH-16): a success toast and the status-bar time, or an error toast that stays and
    /// opens the Output panel.</summary>
    private void OnSavingChanged()
    {
        if (Session.IsSaving)
        {
            return;
        }

        if (Session.LastError is { } error)
        {
            Toast.ShowError(Strings.ToastSaveFailed.Replace("{0}", error, StringComparison.Ordinal));
            CommandLine.ReportFromApp(error, MessageSeverity.Error); // opens the Output tab
            return;
        }

        SavedText = DateTime.Now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        var saved = Strings.ToastSaved.Replace("{0}", SavedText, StringComparison.Ordinal);
        Toast.ShowSuccess(saved);
        CommandLine.ReportFromApp(saved, MessageSeverity.Success);
    }

    public ProjectSessionViewModel Session { get; }

    public CommandLineViewModel CommandLine { get; }

    /// <summary>The host the shell hands its modules and plugins (<see cref="IUiHost"/>).</summary>
    public IUiHost Host => _host;

    public PropertiesViewModel Properties { get; }

    /// <summary>The Properties panel's History tab (SH-29).</summary>
    public HistoryViewModel History { get; }

    public DrcPanelViewModel Drc { get; }

    /// <summary>Every registered contribution: the built-in UI, the basic DRC and the plugins passed in (M5-T13).</summary>
    public PluginRegistry Plugins { get; }

    /// <summary>The active workspace's id: the scope typed commands resolve in first (SH-25).</summary>
    public string? ActiveWorkspace => CommandLine.Registry.ActiveScope;

    /// <summary>The workspace selector (SH-04): the registered workspaces (ADR 0016), in order.</summary>
    public IReadOnlyList<WorkspaceItem> Workspaces { get; }

    /// <summary>View menu: the single-instance document kinds (Devices, Wires, plugin documents), in registration order.</summary>
    public IReadOnlyList<ContributionMenuItem> ViewMenuItems { get; }

    /// <summary>Tools menu: registered commands that asked for a menu item.</summary>
    public IReadOnlyList<ContributionMenuItem> ToolsMenuItems { get; }

    public bool HasToolsMenuItems => ToolsMenuItems.Count > 0;

    /// <summary>Opens (or activates) a document kind's tab; a per-item one (a page) by its item's key.</summary>
    public void OpenView(string viewId, string? key = null) => OpenView(viewId, key, activate: true);

    private void OpenView(string viewId, string? key, bool activate)
    {
        ArgumentNullException.ThrowIfNull(viewId);
        if (_documentTypes.FirstOrDefault(v => v.Id == viewId) is not { } view)
        {
            CommandLine.Report(Strings.Format(Strings.ViewUnknown, viewId), MessageSeverity.Warning);
            return;
        }

        if (view.IsPerItem && key is null)
        {
            CommandLine.Report(Strings.Format(Strings.ViewNeedsItem, viewId), MessageSeverity.Warning);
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
        OnPropertyChanged(nameof(DocumentTitle)); // the new tab's item title arrived after its activation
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
        if (OpenDocument(new DocumentRef(viewId, key)) is { } document)
        {
            _factory.CloseDockable(document);
        }
    }

    /// <summary>A kind of document tab the shell can open (a module's or plugin's <see cref="IDocumentKind"/>).</summary>
    private sealed record DocumentType(
        string Id,
        string Title,
        bool IsPerItem,
        bool OpenOnStart,
        Func<IUiHost, string?, object> Create,
        IReadOnlyList<string> StatusFields,
        Func<ProjectDocument, IReadOnlyList<DocumentEntry>> ListDocuments,
        Func<ProjectDocument, string?, string?> StatusText,
        bool UsesWholeWidth = false,
        Func<string?, bool>? ClosesWithProject = null,
        IReadOnlyList<string>? RibbonTabs = null);

    [RelayCommand]
    private void OpenViewFromMenu(string viewId) => OpenView(viewId);

    [RelayCommand]
    private void RunContributedCommand(string name) => CommandLine.Invoke(name);

    /// <summary>Shows a dialog the window builds itself (Settings) through the shell's dialog service, so it follows the
    /// same conventions as every other dialog (SH-20: size and position remembered).</summary>
    public Task ShowDialogAsync(object dialog) => _dialogs.ShowAsync(dialog);

    /// <summary>A Settings dialog over every registered settings page (SH-21); dispose it when the dialog closes.</summary>
    public SettingsDialogViewModel CreateSettingsDialog(string? pageId = null) =>
        new(Plugins.SettingsPages, _host, ContentOrError, message => CommandLine.Report(message, MessageSeverity.Error), pageId);

    /// <summary>File ▸ Settings (SH-21), on one page when <paramref name="pageId"/> names one (D-71, LIBSOURCES).</summary>
    public async Task ShowSettingsAsync(string? pageId = null)
    {
        using var settings = CreateSettingsDialog(pageId);
        await ShowDialogAsync(new Views.SettingsDialog { DataContext = settings }).ConfigureAwait(true);
    }

    Task IShellViews.ShowSettingsAsync(string? pageId) => ShowSettingsAsync(pageId);

    /// <summary>D-109: the Properties dialog over the same contributions as the Properties column.</summary>
    public async Task ShowPropertiesAsync(IReadOnlyCollection<EntityRef> items)
    {
        if (Session.Store is not { } store || items.Count == 0)
        {
            return;
        }

        var dialog = new PropertiesDialogViewModel(store, _host, Plugins.PropertySections, items);
        if (dialog.Pages.Count > 0)
        {
            await ShowDialogAsync(new Views.PropertiesDialog { DataContext = dialog }).ConfigureAwait(true);
        }
    }

    Task IShellViews.ShowPropertiesAsync(IReadOnlyCollection<EntityRef> items) => ShowPropertiesAsync(items);

    /// <summary>The selection shared by the Project panel, Devices grid, every sheet canvas and Properties (M5-T9).</summary>
    public SelectionModel Selection { get; } = new();

    /// <summary>The Delete key: the same DELETE command the command line runs (docs/07-ui-ux.md section 4).</summary>
    [RelayCommand]
    private void DeleteSelection() => CommandLine.Invoke("DELETE");

    /// <summary>Ctrl+PgDn: the next document of the active per-item kind (the next page).</summary>
    [RelayCommand]
    private void NextSheet() => StepDocument(+1);

    /// <summary>Ctrl+PgUp: the previous document of the active per-item kind (the previous page).</summary>
    [RelayCommand]
    private void PreviousSheet() => StepDocument(-1);

    /// <summary>The page keys and buttons step through the active per-item kind's documents in its list's order,
    /// wrapping around; from any other document (a table, Welcome) they open the first document of the per-item kind that
    /// opens with the project (page 1). They start no command, so a command or question waiting for input stays (and a
    /// wire waiting for its other page continues on the page shown).</summary>
    private void StepDocument(int offset)
    {
        if (Session.Store?.Current is not { } project)
        {
            return;
        }

        var activeType = _host.ActiveDocument is { } active ? _documentTypes.FirstOrDefault(t => t.Id == active.Kind) : null;
        List<string> Keys(DocumentType t) =>
            [.. (FromContribution(t.Id, () => t.ListDocuments(project)) ?? []).Select(e => e.Key).OfType<string>()];

        // A per-item kind that lists no documents (a plugin's, which keeps the default list) steps like any other
        // document: to the first document of the kind that opens with the project.
        var type = activeType is { IsPerItem: true } ? activeType : null;
        var keys = type is null ? [] : Keys(type);
        if (keys.Count == 0)
        {
            type = _documentTypes.FirstOrDefault(t => t is { IsPerItem: true, OpenOnStart: true });
            keys = type is null ? [] : Keys(type);
        }

        if (type is null || keys.Count == 0)
        {
            return;
        }

        var index = ReferenceEquals(type, activeType) && _host.ActiveDocument?.Key is { } key ? keys.IndexOf(key) : -1;
        var next = index < 0 ? 0 : (((index + offset) % keys.Count) + keys.Count) % keys.Count;
        OpenView(type.Id, keys[next]);
    }

    void IShellCommands.ShowProperties() => ShowProperties();

    /// <summary>Settings key of the folder each project last exported a PDF to (RP-01: "the last folder is kept per project").</summary>
    private const string PdfFoldersKey = "output.pdfFolders";

    /// <summary>EXPORTPDF / PRINT (RP-01, RP-02): the dialog over a snapshot of the open project; the page shown now is
    /// its *Current page*.</summary>
    async Task IShellCommands.ExportPdfAsync(bool print)
    {
        if (Session.Store?.Current is not { } document)
        {
            return;
        }

        try
        {
            var current = _host.ActiveDocument?.Key is { } key && Guid.TryParse(key, out var id) && document.Sheets.ContainsKey(new SheetId(id))
                ? new SheetId(id)
                : (SheetId?)null;
            var folders = _host.Settings.Get(PdfFoldersKey, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
            var projectKey = Session.ProjectFolder ?? string.Empty;
            var suggested = global::Dcad.App.Output.ExportPdfViewModel.SuggestedPath(Session.ProjectFolder, folders.GetValueOrDefault(projectKey), document.Meta.Name, DateTimeOffset.Now);
            var viewModel = new global::Dcad.App.Output.ExportPdfViewModel(document, Session.Library, current, suggested, print, (message, severity) => CommandLine.Report(message, severity),
                folder =>
                {
                    var kept = _host.Settings.Get(PdfFoldersKey, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
                    kept[projectKey] = folder;
                    _host.Settings.Set(PdfFoldersKey, kept);
                });
            await _dialogs.ShowAsync(new global::Dcad.App.Output.ExportPdfDialog { DataContext = viewModel }).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            CommandLine.Report(Strings.Format(Strings.PdfWriteFailed, document.Meta.Name, ex.Message), MessageSeverity.Error);
        }
    }

    private const string TableFoldersKey = "output.tableFolders";

    async Task IShellCommands.ExportTablesAsync(string? only)
    {
        if (Session.Store?.Current is not { } document)
        {
            return;
        }

        try
        {
            var projectKey = Session.ProjectFolder ?? string.Empty;
            var folders = _host.Settings.Get(TableFoldersKey, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
            var folder = global::Dcad.App.Output.ExportTablesViewModel.SuggestedFolder(Session.ProjectFolder, folders.GetValueOrDefault(projectKey));
            var viewModel = new global::Dcad.App.Output.ExportTablesViewModel(document, Session.Library, Plugins.ReportRenderers, folder,
                (message, severity) => CommandLine.Report(message, severity), only,
                written =>
                {
                    var kept = _host.Settings.Get(TableFoldersKey, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
                    kept[projectKey] = written;
                    _host.Settings.Set(TableFoldersKey, kept);
                });
            await _dialogs.ShowAsync(new global::Dcad.App.Output.ExportTablesDialog { DataContext = viewModel }).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            CommandLine.Report(Strings.Format(Strings.TablesWriteFailed, document.Meta.Name, ex.Message), MessageSeverity.Error);
        }
    }

    /// <summary>RELEASE (CR-48): the check first, so the dialog can show what it found and the DRC tab lists it.</summary>
    async Task IShellCommands.ReleaseAsync()
    {
        if (Session.Store is not { } store)
        {
            return;
        }

        var summary = Drc.Run();
        Output.Show(OutputViewModel.DrcTabId);
        var viewModel = new global::Dcad.App.Output.ReleaseViewModel(store, [.. Drc.Issues.Select(i => i.Issue)], summary, DateTimeOffset.Now, (message, severity) => CommandLine.Report(message, severity));
        await _dialogs.ShowAsync(new global::Dcad.App.Output.ReleaseDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    /// <summary>The DRC command: runs the rules, shows the DRC list, and returns the summary for the command line.</summary>
    (string Summary, MessageSeverity Severity) IShellCommands.RunDrc()
    {
        var summary = Drc.Run();
        Output.Show(OutputViewModel.DrcTabId);
        Toast.ShowSuccess(summary);

        // Issues are the DRC tab's to show: a line of severity Error would take the panel to the Output tab.
        return (summary, Drc.HasIssues ? MessageSeverity.Warning : MessageSeverity.Success);
    }

    /// <summary>A link of the Output panel (SH-12): selects what it names and zooms to it, like an issue of the DRC tab. If
    /// that is gone by now the selection stays as it is.</summary>
    private void ShowEntity(EntityRef entity)
    {
        var document = Session.Store?.Current;
        SelectionTarget? target = entity.Kind switch
        {
            EntityKind.Device when document?.Devices.ContainsKey(new DeviceId(entity.Id)) == true =>
                new SelectionTarget { Devices = ImmutableHashSet.Create(new DeviceId(entity.Id)) },
            EntityKind.Wire when document?.Wires.ContainsKey(new WireId(entity.Id)) == true =>
                new SelectionTarget { Wires = ImmutableHashSet.Create(new WireId(entity.Id)) },
            _ => null,
        };
        if (target is null)
        {
            CommandLine.ReportFromApp(Strings.RevealNothingDrawn, MessageSeverity.Warning);
            return;
        }

        _host.Selection.SelectEntities(target, origin: this);
        _host.RevealSelection();
    }

    /// <summary>Asks the document kinds to show the shared selection, the active document's kind first; reported when
    /// none draws any of it.</summary>
    bool IShellViews.RevealSelection()
    {
        var active = _host.ActiveDocument?.Kind;
        foreach (var kind in Plugins.DocumentKinds.OrderBy(k => k.Id == active ? 0 : 1))
        {
            if (FromContribution(kind.Id, () => kind.Reveal(_host) ? kind : null) is not null)
            {
                return true;
            }
        }

        CommandLine.ReportFromApp(Strings.RevealNothingDrawn, MessageSeverity.Warning);
        return false;
    }

    /// <summary>Contributions that follow the host from the start (<see cref="IHostAttachable"/>, e.g. the pages a
    /// document kind keeps) are told it exists, before any project opens; one that fails is reported, not fatal.</summary>
    private void AttachContributions()
    {
        IEnumerable<object> contributions =
        [
            .. Plugins.Workspaces, .. Plugins.DocumentKinds, .. Plugins.Panels, .. Plugins.Commands,
            .. Plugins.NavigationTabs, .. Plugins.SettingsPages, .. Plugins.PropertyEditors,
        ];
        foreach (var attachable in contributions.OfType<IHostAttachable>().Distinct())
        {
            FromContribution(attachable.GetType().Name, () =>
            {
                attachable.Attach(_host);
                return attachable;
            });
        }
    }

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
            if (_documentTypes.FirstOrDefault(t => t.Id == group.Key) is not { IsPerItem: true, ListDocuments: var list })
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
        OnPropertyChanged(nameof(DocumentTitle));
        OnPropertyChanged(nameof(PageStatus));
    }

    /// <summary>New page (ribbon, palette): the NEWSHEET command.</summary>
    [RelayCommand(CanExecute = nameof(HasOpenProject))]
    private void NewSheet() => CommandLine.Invoke("NEWSHEET");

    private void OnProjectChanged()
    {
        if (ReferenceEquals(_sheetsStore, Session.Store))
        {
            return;
        }

        // The tabs still open belong to the project being left: remember them for when it opens again (SH-18).
        SaveProjectLayout();
        _layoutFolder = null;
        _layoutRestoredFor = null;

        // A per-item tab (a page) names an item of the project that was open: it closes with it - unless its kind says it
        // does not (an editor of a library part). Its unsaved changes were asked about before the project went (D-81).
        foreach (var tab in _openDocuments.Where(d => d.Value.Key is not null && ClosesWithProject(d.Value)).Select(d => d.Key).ToList())
        {
            _closeConfirmed.Add(tab);
            _factory.CloseDockable(tab);
        }

        Selection.Attach(Session.Store);
        Revision.Follow(Session.Store);

        if (_sheetsStore is { } previous)
        {
            previous.DocumentChanged -= OnStoreDocumentChanged;
        }

        _sheetsStore = Session.Store;
        if (_sheetsStore is { } current)
        {
            current.DocumentChanged += OnStoreDocumentChanged;
        }

        // The Welcome page is for when no project is open (SH-19): it closes when one opens and comes back when it closes.
        if (Session.Store is null)
        {
            ShowWelcomePage();
        }
        else
        {
            CloseWelcomePage();
        }

        // Each per-item kind that opens with the project opens its first document (the first page).
        if (Session.Store?.Current is { } project)
        {
            foreach (var type in _documentTypes.Where(t => t is { IsPerItem: true, OpenOnStart: true }))
            {
                if ((FromContribution(type.Id, () => type.ListDocuments(project)) ?? []).FirstOrDefault(e => e.Key is not null) is { Key: { } first })
                {
                    OpenView(type.Id, first);
                }
            }
        }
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
            CommandLine.Report(message, MessageSeverity.Error);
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
            CommandLine.Report(string.Format(System.Globalization.CultureInfo.CurrentCulture, ContributionFailedFormat, kind, ex.Message), MessageSeverity.Error);
            return null;
        }
    }

    private void OnDocumentClosed(IDockable? dockable)
    {
        if (dockable is null)
        {
            return;
        }

        _factory.ReleaseContent(dockable);
        if (ReferenceEquals(dockable, _welcomeTab))
        {
            _welcomeTab = null;
            OnPropertyChanged(nameof(IsWelcomePageOpen));
        }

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

    private void UpdateTitle()
    {
        Title = Session.Store is null ? "DCAD One" : $"{Session.ProjectName}{(Session.IsDirty ? "*" : string.Empty)} - DCAD One";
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

    // D-81: Undo / Redo / Save act on the active tab when it keeps its own history or is saved on its own (a part
    // editor), else on the project. The typed UNDO / REDO always mean the project's.
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (ActiveHistory is { } history)
        {
            history.Undo();
        }
        else
        {
            CommandLine.Invoke("UNDO");
        }
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (ActiveHistory is { } history)
        {
            history.Redo();
        }
        else
        {
            CommandLine.Invoke("REDO");
        }
    }

    public bool CanUndo => ActiveHistory?.CanUndo ?? Session.CanUndo;

    /// <summary>The Undo button's tip (SE-17): "Undo (Ctrl+Z) - Move 3 symbols" when there is a step to undo.</summary>
    public string UndoTooltip => (ActiveHistory is { } h ? h.UndoDescription : Session.UndoDescription) is { } step ? $"{Strings.QatUndo} - {step}" : Strings.QatUndo;

    /// <summary>The Redo button's tip (SE-17).</summary>
    public string RedoTooltip => (ActiveHistory is { } h ? h.RedoDescription : Session.RedoDescription) is { } step ? $"{Strings.QatRedo} - {step}" : Strings.QatRedo;

    public bool CanRedo => ActiveHistory?.CanRedo ?? Session.CanRedo;

    /// <summary>Ctrl+S, the title bar's Save and File ▸ Save: the active editor tab when it is saved on its own (D-81),
    /// else the project.</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (_activeSaveable is { IsEditing: true } document)
        {
            await document.SaveAsync().ConfigureAwait(true);
        }
        else
        {
            await Session.SaveProjectCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    private IEditHistory? _activeHistory;

    private IEditHistory? ActiveHistory => _activeHistory is { IsEditing: true } history ? history : null;

    private ISaveableDocument? _activeSaveable;
    private readonly IProjectDialogService _projectDialogs;
    private readonly HashSet<IDockable> _closeConfirmed = [];

    /// <summary>Follows the editing contracts of the active tab's content (it may be created after the activation).</summary>
    private void FollowActiveEditing()
    {
        var tab = _host.ActiveDocument is { } active ? OpenDocument(active) : null;
        var history = tab is null ? null : _factory.ContentOf<IEditHistory>(tab);
        if (!ReferenceEquals(history, _activeHistory))
        {
            if (_activeHistory is { } old)
            {
                old.HistoryChanged -= OnActiveHistoryChanged;
            }

            _activeHistory = history;
            if (history is not null)
            {
                history.HistoryChanged += OnActiveHistoryChanged;
            }

            OnActiveHistoryChanged(this, EventArgs.Empty);
        }

        _activeSaveable = tab is null ? null : _factory.ContentOf<ISaveableDocument>(tab);
    }

    private void OnActiveHistoryChanged(object? sender, EventArgs e)
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoTooltip));
        OnPropertyChanged(nameof(RedoTooltip));
    }

    /// <summary>A dirty editor tab is not closed at once: the user is asked (Save / Don't save / Cancel) and the tab closes
    /// after the answer (Dock's closing event has no async form, so this is the usual two-step pattern).</summary>
    private void OnDocumentClosing(object? sender, Dock.Model.Core.Events.DockableClosingEventArgs e)
    {
        if (e.Dockable is not { } tab || _closeConfirmed.Remove(tab) || _factory.ContentOf<ISaveableDocument>(tab) is not { IsDirty: true } document)
        {
            return;
        }

        e.Cancel = true;
        BackgroundTask.Run(ConfirmCloseAsync(tab, document));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a prompt whose task is discarded; reported on the Output line.")]
    private async Task ConfirmCloseAsync(IDockable tab, ISaveableDocument document)
    {
        try
        {
            if (await ResolveAsync(tab, document).ConfigureAwait(true))
            {
                _closeConfirmed.Add(tab);
                _factory.CloseDockable(tab);
            }
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            CommandLine.Report(ex.Message, MessageSeverity.Error);
        }
    }

    /// <summary>Asks about one dirty document: true = it may go (saved, or its changes dropped).</summary>
    private async Task<bool> ResolveAsync(IDockable tab, ISaveableDocument document) =>
        await _projectDialogs.ConfirmUnsavedChangesAsync(tab.Title ?? string.Empty).ConfigureAwait(true) switch
        {
            UnsavedChangesChoice.Save => await document.SaveAsync().ConfigureAwait(true),
            UnsavedChangesChoice.Discard => true,
            _ => false,
        };

    private bool ClosesWithProject(DocumentRef reference) =>
        _documentTypes.FirstOrDefault(t => t.Id == reference.Kind) is { } type
        && FromContribution(type.Id, () => (object)(type.ClosesWithProject?.Invoke(reference.Key) ?? type.IsPerItem)) is not false;

    /// <summary>Before the project closes (D-81): the dirty editor tabs that close with it are asked about, in tab order.
    /// Tabs that stay (an editor of a library part) are asked only when the app closes.</summary>
    private Task<bool> ResolveUnsavedDocumentsAsync() => ResolveDocumentsAsync(onlyClosingWithProject: true);

    /// <summary>Before the app closes: every dirty editor tab, then the project.</summary>
    public async Task<bool> ResolveEverythingAsync()
    {
        try
        {
            return await ResolveDocumentsAsync(onlyClosingWithProject: false).ConfigureAwait(true)
                && await Session.ResolveUnsavedChangesAsync().ConfigureAwait(true);
        }
        finally
        {
            _resolvingAll = false;
        }
    }

    private bool _resolvingAll;

    private async Task<bool> ResolveDocumentsAsync(bool onlyClosingWithProject)
    {
        if (_resolvingAll)
        {
            return true; // the app's close asked them all already; the project's own question follows
        }

        foreach (var (tab, reference) in _openDocuments.ToList())
        {
            if ((!onlyClosingWithProject || (reference.Key is not null && ClosesWithProject(reference)))
                && _factory.ContentOf<ISaveableDocument>(tab) is { IsDirty: true } document
                && !await ResolveAsync(tab, document).ConfigureAwait(true))
            {
                return false;
            }
        }

        _resolvingAll = !onlyClosingWithProject;
        return true;
    }

    public bool HasOpenProject => Session.Store is not null;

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

    partial void OnIsProjectPaneVisibleChanged(bool value)
    {
        IsLeftColumnSlidOut = false; // docked or collapsed: either way no longer lying over the drawing
        UpdateHistoryShown();
        SaveSettings();
    }

    partial void OnIsPropertiesPaneVisibleChanged(bool value)
    {
        IsRightColumnSlidOut = false; // docked or collapsed: either way no longer lying over the drawing
        UpdateHistoryShown();
        SaveSettings();
    }

    private DrawingModes CurrentDrawingModes => new(IsGridEnabled, IsSnapEnabled, IsOrthoEnabled, IsGridVisible, IsMarkersVisible);

    /// <summary>A status-bar toggle changed: the host tells every drawing document, and the setting is saved.</summary>
    private void OnDrawingModesChanged()
    {
        _host.DrawingModes = CurrentDrawingModes;
        SaveSettings();
    }

    /// <summary>The one place the active document changes: the host tells modules, and the shell's own title, status
    /// and ribbon follow directly (not through a host event, whose fault barrier would hide a shell bug).</summary>
    private void SetActiveDocument(DocumentRef? document)
    {
        var kindChanged = _host.ActiveDocument?.Kind != document?.Kind;
        _host.ActiveDocument = document;
        FollowActiveEditing();
        OnPropertyChanged(nameof(DocumentTitle));
        OnPropertyChanged(nameof(PageStatus));
        if (kindChanged)
        {
            UpdateDocumentChrome();
            Ribbon?.SetContext(SelectedKinds());
        }
    }

    partial void OnIsGridEnabledChanged(bool value) => OnDrawingModesChanged();

    partial void OnIsSnapEnabledChanged(bool value) => OnDrawingModesChanged();

    partial void OnIsOrthoEnabledChanged(bool value) => OnDrawingModesChanged();

    partial void OnIsGridVisibleChanged(bool value) => OnDrawingModesChanged();

    partial void OnIsMarkersVisibleChanged(bool value) => OnDrawingModesChanged();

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
        if (_initializing || _batchingSettings)
        {
            return;
        }

        // Load-then-with, not a fresh AppSettings { ... }: ProjectSessionViewModel also persists to
        // this same file (RecentProjects) - overwriting the whole record here would wipe that out.
        _settingsStore.TryUpdate(current => current with
        {
            Theme = Theme,
            Language = Language,
            ShowProjectPane = _beforeFocusMode?.LeftColumn ?? IsProjectPaneVisible,
            RibbonCollapsed = _beforeFocusMode?.RibbonCollapsed ?? Ribbon.IsCollapsed,
            LeftColumnWidth = LeftColumnWidth,
            RightColumnWidth = RightColumnWidth,
            ActiveNavigationTab = SelectedNavTab?.Id,
            ShowPropertiesPane = _beforeFocusMode?.Properties ?? IsPropertiesPaneVisible,
            OutputOpen = _beforeFocusMode?.Output ?? Output.StaysOpen,
            OutputPinned = Output.IsPinned,
            GridEnabled = IsGridEnabled,
            SnapEnabled = IsSnapEnabled,
            OrthoEnabled = IsOrthoEnabled,
            ShowGrid = IsGridVisible,
            ShowMarkers = IsMarkersVisible,
            UiScale = UiScale,
            PromptNearCursor = PromptNearCursor,
        });
    }
}
