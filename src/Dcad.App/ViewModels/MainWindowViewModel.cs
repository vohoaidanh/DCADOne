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
using Dcad.App.Schematic;
using Dcad.App.Selection;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.ViewModels;

/// <summary>
/// The main window's shell state (M5-T2): dock layout, status-bar toggles, theme and language,
/// all persisted via <see cref="AppSettingsStore"/>. Language changes apply on the next restart,
/// per docs/10-implementation-plan.md's M5-T2 "done when" criterion.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject, ISchematicHost
{
    private const string SheetDocumentPrefix = "Sheet:";

    private readonly DcadDockFactory _factory;
    private readonly AppSettingsStore _settingsStore;
    private readonly INewDeviceDialogService _newDeviceDialogs;
    private readonly IPinPickerDialogService _pinPickerDialogs;
    private PendingOffSheetWire? _pendingWire;
    private readonly Dictionary<SheetId, (SheetEditorViewModel Editor, IDockable Document)> _openSheets = [];
    private DocumentStore? _sheetsStore;
    private bool _initializing = true;
    private bool _syncingFromDock;

    /// <summary>The sheet tab the user last activated (M5-T7); what the command line's schematic commands act on.</summary>
    [ObservableProperty]
    private SheetEditorViewModel? _activeSheet;

    [ObservableProperty]
    private string _title = "dcad";

    [ObservableProperty]
    private bool _isProjectPaneVisible = true;

    [ObservableProperty]
    private bool _isPropertiesPaneVisible = true;

    [ObservableProperty]
    private bool _isMessagesPaneVisible = true;

    [ObservableProperty]
    private bool _isCommandPaneVisible = true;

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

    public MainWindowViewModel()
        : this(new AppSettingsStore(), new AvaloniaProjectDialogService(), new AvaloniaNewDeviceDialogService(), BundledLibrary.Load())
    {
    }

    public MainWindowViewModel(
        AppSettingsStore settingsStore,
        IProjectDialogService? projectDialogs = null,
        INewDeviceDialogService? newDeviceDialogs = null,
        InMemoryPartCatalog? library = null,
        IPinPickerDialogService? pinPickerDialogs = null)
    {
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
        DeviceGrid = new DeviceGridViewModel(Session, Selection);
        ProjectTree = new ProjectTreeViewModel(Session, id => OpenSheet(id), PlaceDeviceOnActiveSheet, Selection);
        Properties = new PropertiesViewModel(Session, Selection, WireDefaults);
        Drc = new DrcPanelViewModel(Session, Selection, selection => RevealSelection(selection));
        _factory = new DcadDockFactory(CommandLine, DeviceGrid, ProjectTree, Properties, Drc);
        var layout = _factory.CreateLayout();
        _factory.InitLayout(layout);
        Layout = layout;

        // The dock's own chrome (e.g. the 'X' on a tool's tab) can hide/close/restore a pane
        // directly, bypassing the Is...PaneVisible setters below; these keep that in sync instead
        // of going out of sync with the View > Panels checkmarks and the next-start default.
        _factory.DockableHidden += (_, e) => SyncPaneVisibleFromDock(e.Dockable?.Id, visible: false);
        _factory.DockableClosed += (_, e) =>
        {
            SyncPaneVisibleFromDock(e.Dockable?.Id, visible: false);
            OnSheetDocumentClosed(e.Dockable);
        };
        _factory.DockableRestored += (_, e) => SyncPaneVisibleFromDock(e.Dockable?.Id, visible: true);
        _factory.ActiveDockableChanged += (_, e) => OnDocumentActivated(e.Dockable);
        _factory.FocusedDockableChanged += (_, e) => OnDocumentActivated(e.Dockable);

        var settings = _settingsStore.Load();
        Theme = settings.Theme;
        Language = settings.Language;
        IsProjectPaneVisible = settings.ShowProjectPane;
        IsPropertiesPaneVisible = settings.ShowPropertiesPane;
        IsMessagesPaneVisible = settings.ShowMessagesPane;
        IsCommandPaneVisible = settings.ShowCommandPane;
        IsGridEnabled = settings.GridEnabled;
        IsSnapEnabled = settings.SnapEnabled;
        IsOrthoEnabled = settings.OrthoEnabled;
        _initializing = false;
        UpdateTitle();
    }

    public IRootDock Layout { get; }

    public ProjectSessionViewModel Session { get; }

    public CommandLineViewModel CommandLine { get; }

    public DeviceGridViewModel DeviceGrid { get; }

    public ProjectTreeViewModel ProjectTree { get; }

    public PropertiesViewModel Properties { get; }

    public DrcPanelViewModel Drc { get; }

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
            ActiveSheet = open.Editor;
            return open.Editor;
        }

        var editor = new SheetEditorViewModel(store, sheetId, WireDefaults, Selection);
        editor.ApplyModes(IsGridEnabled, IsSnapEnabled, IsOrthoEnabled);
        editor.Message += (_, message) => CommandLine.Report(message);
        editor.SecondWireQuestion += (_, prompt) => CommandLine.Ask("WIRE", prompt, answer =>
        {
            editor.AnswerSecondWire(answer);
            return null;
        });
        editor.SheetRemoved += (_, _) => CloseSheet(sheetId);
        editor.PendingWireEnded += (_, completed) => EndPendingWire(completed);
        var document = _factory.AddSheetDocument(SheetDocumentPrefix + sheetId, editor);
        editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SheetEditorViewModel.Title))
            {
                document.Title = editor.Title;
            }
        };
        _openSheets[sheetId] = (editor, document);
        ActiveSheet = editor;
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
    private void NextSheet() => StepSheet(+1);

    /// <summary>Ctrl+PgUp: the previous sheet by number.</summary>
    [RelayCommand]
    private void PreviousSheet() => StepSheet(-1);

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
        IsMessagesPaneVisible = true;
        return Drc.Run();
    }

    /// <summary>
    /// Shows <paramref name="selection"/> on a sheet (M5-T10, "click to zoom to entity"): the active sheet if it draws
    /// any of it, else the lowest-numbered sheet that does; opens that tab and zooms to the selected items there.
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

        var target = ActiveSheet is { IsRemoved: false, Sheet: { } active } && Shows(active)
            ? active.Id
            : store.Current.Sheets.Values.OrderBy(s => s.Number).FirstOrDefault(Shows)?.Id;
        if (target is not { } sheetId)
        {
            CommandLine.Report(Strings.DrcNothingToShow);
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

        Selection.Attach(Session.Store);
        _pendingWire = null;

        _sheetsStore = Session.Store;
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

        open.Editor.Dispose();
        if (ReferenceEquals(ActiveSheet, open.Editor))
        {
            ActiveSheet = _openSheets.Values.Select(s => s.Editor).FirstOrDefault();
        }
    }

    private void OnSheetDocumentClosed(IDockable? dockable)
    {
        if (TrySheetOf(dockable, out var sheetId))
        {
            RemoveSheet(sheetId);
        }
    }

    private void OnDocumentActivated(IDockable? dockable)
    {
        if (TrySheetOf(dockable, out var sheetId) && _openSheets.TryGetValue(sheetId, out var open))
        {
            ActiveSheet = open.Editor;
        }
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
        foreach (var (editor, _) in _openSheets.Values)
        {
            editor.ApplyModes(IsGridEnabled, IsSnapEnabled, IsOrthoEnabled);
        }
    }

    private void UpdateTitle() =>
        Title = Session.Store is null ? "dcad" : $"{Session.ProjectName}{(Session.IsDirty ? "*" : string.Empty)} - dcad";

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

    partial void OnIsProjectPaneVisibleChanged(bool value) => SetPaneVisible("ProjectPane", value);

    partial void OnIsPropertiesPaneVisibleChanged(bool value) => SetPaneVisible("PropertiesPane", value);

    partial void OnIsMessagesPaneVisibleChanged(bool value) => SetPaneVisible("MessagesPane", value);

    partial void OnIsCommandPaneVisibleChanged(bool value) => SetPaneVisible("CommandPane", value);

    partial void OnIsGridEnabledChanged(bool value)
    {
        ApplyModesToSheets();
        SaveSettings();
    }

    partial void OnIsSnapEnabledChanged(bool value)
    {
        ApplyModesToSheets();
        SaveSettings();
    }

    partial void OnIsOrthoEnabledChanged(bool value)
    {
        ApplyModesToSheets();
        SaveSettings();
    }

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

    private void SetPaneVisible(string toolDockId, bool visible)
    {
        if (!_syncingFromDock && _factory.GetPane(toolDockId) is { } pane)
        {
            if (visible)
            {
                _factory.RestoreDockable(pane);
            }
            else
            {
                _factory.HideDockable(pane);
            }
        }

        SaveSettings();
    }

    private void SyncPaneVisibleFromDock(string? dockableId, bool visible)
    {
        _syncingFromDock = true;
        try
        {
            switch (dockableId)
            {
                case "ProjectPane":
                    IsProjectPaneVisible = visible;
                    break;
                case "PropertiesPane":
                    IsPropertiesPaneVisible = visible;
                    break;
                case "MessagesPane":
                    IsMessagesPaneVisible = visible;
                    break;
                case "CommandPane":
                    IsCommandPaneVisible = visible;
                    break;
            }
        }
        finally
        {
            _syncingFromDock = false;
        }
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
            ShowMessagesPane = IsMessagesPaneVisible,
            ShowCommandPane = IsCommandPaneVisible,
            GridEnabled = IsGridEnabled,
            SnapEnabled = IsSnapEnabled,
            OrthoEnabled = IsOrthoEnabled,
        });
    }
}
