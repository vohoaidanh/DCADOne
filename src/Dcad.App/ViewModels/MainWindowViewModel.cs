// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Docking;
using Dcad.App.Localization;
using Dcad.App.Parts;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.Core.Library;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Dcad.App.ViewModels;

/// <summary>
/// The main window's shell state (M5-T2): dock layout, status-bar toggles, theme and language,
/// all persisted via <see cref="AppSettingsStore"/>. Language changes apply on the next restart,
/// per docs/10-implementation-plan.md's M5-T2 "done when" criterion.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly DcadDockFactory _factory;
    private readonly AppSettingsStore _settingsStore;
    private readonly INewDeviceDialogService _newDeviceDialogs;
    private bool _initializing = true;
    private bool _syncingFromDock;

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
        InMemoryPartCatalog? library = null)
    {
        _settingsStore = settingsStore;
        _newDeviceDialogs = newDeviceDialogs ?? new AvaloniaNewDeviceDialogService();
        Session = new ProjectSessionViewModel(projectDialogs ?? new AvaloniaProjectDialogService(), settingsStore, library: library);
        Session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
            {
                NewDeviceCommand.NotifyCanExecuteChanged();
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

        CommandLine = new CommandLineViewModel(Session, () => NewDeviceCommand.Execute(null));
        DeviceGrid = new DeviceGridViewModel(Session);

        _factory = new DcadDockFactory(CommandLine, DeviceGrid);
        var layout = _factory.CreateLayout();
        _factory.InitLayout(layout);
        Layout = layout;

        // The dock's own chrome (e.g. the 'X' on a tool's tab) can hide/close/restore a pane
        // directly, bypassing the Is...PaneVisible setters below; these keep that in sync instead
        // of going out of sync with the View > Panels checkmarks and the next-start default.
        _factory.DockableHidden += (_, e) => SyncPaneVisibleFromDock(e.Dockable?.Id, visible: false);
        _factory.DockableClosed += (_, e) => SyncPaneVisibleFromDock(e.Dockable?.Id, visible: false);
        _factory.DockableRestored += (_, e) => SyncPaneVisibleFromDock(e.Dockable?.Id, visible: true);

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

    partial void OnIsGridEnabledChanged(bool value) => SaveSettings();

    partial void OnIsSnapEnabledChanged(bool value) => SaveSettings();

    partial void OnIsOrthoEnabledChanged(bool value) => SaveSettings();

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
