// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.App.Ribbon;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>A format on the File ▸ Export page (RP-09): what it writes, and the command that does it - or the step that
/// brings it.</summary>
public sealed record BackstageExportChoice(string Title, string Note, string Icon, ICommand? Command, string? Later)
{
    public bool IsAvailable => Command is not null;
}

/// <summary>
/// The File backstage (SH-07): clicking File covers the window below the title bar with a blue navigation column
/// and a content pane; Esc returns. Pages: Info (project summary), New, Recent. Actions close the backstage and run
/// the existing project commands (Open, Save, Save as) or ask the window for Settings / Exit; Export is a page of the
/// formats (RP-09) and Print runs PRINT. Items of later plan steps (Close, Import) are shown disabled with their step.
/// </summary>
public sealed partial class BackstageViewModel : ObservableObject
{
    public const string InfoPageId = "SH-FILE-01";
    public const string NewPageId = "SH-FILE-02";
    public const string RecentPageId = "SH-FILE-04";
    public const string ExportPageId = "SH-FILE-09";

    private readonly ProjectSessionViewModel _session;
    private readonly Action<string>? _runCommand;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private BackstageItemViewModel? _selectedPage;

    /// <param name="runCommand">Runs a typed command (Export PDF, Print are the shell's commands, RP-09).</param>
    public BackstageViewModel(ProjectSessionViewModel session, Action<string>? runCommand = null)
    {
        _session = session;
        _runCommand = runCommand;
        ExportChoices =
        [
            new(Strings.BackstageExportPdf, Strings.BackstageExportPdfNote, "export-pdf", Typed("EXPORTPDF"), null),
            new(Strings.BackstageExportTables, Strings.BackstageExportTablesNote, "export-tables", Typed("EXPORTTABLES"), null),
            new(Strings.BackstageExportDxf, Strings.BackstageExportDxfNote, "image", null, Strings.Format(Strings.BackstageExportLater, "M8")),
            new(Strings.BackstageExportSvg, Strings.BackstageExportSvgNote, "image", null, Strings.Format(Strings.BackstageExportLater, "U4.8")),
        ];
        Items = [.. ShellRibbonLayout.Backstage.Select(CreateItem)];
        _session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ProjectSessionViewModel.Store) or nameof(ProjectSessionViewModel.ProjectFolder))
            {
                OnPropertyChanged(string.Empty); // the Info page reads the session
            }
        };
    }

    /// <summary>The window shows the Settings dialog (SH-FILE-11).</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>The window closes, with the unsaved-changes prompt (SH-FILE-12).</summary>
    public event EventHandler? ExitRequested;

    public IReadOnlyList<BackstageItemViewModel> Items { get; }

    public ProjectSessionViewModel Session => _session;

    public bool IsInfoPage => SelectedPage?.Id == InfoPageId;

    public bool IsNewPage => SelectedPage?.Id == NewPageId;

    public bool IsRecentPage => SelectedPage?.Id == RecentPageId;

    public bool IsExportPage => SelectedPage?.Id == ExportPageId;

    /// <summary>The formats of the Export page, in order; a later one is shown with its step.</summary>
    public IReadOnlyList<BackstageExportChoice> ExportChoices { get; }

    public bool HasProject => _session.Store is not null;

    public string ProjectName => _session.ProjectName;

    public string? ProjectFolder => _session.ProjectFolder;

    public int SheetCount => _session.Store?.Current.Sheets.Count ?? 0;

    public int DeviceCount => _session.Store?.Current.Devices.Count ?? 0;

    public int WireCount => _session.Store?.Current.Wires.Count ?? 0;

    /// <summary>File: opens on Info when a project is open, else on New.</summary>
    [RelayCommand]
    private void Open()
    {
        SelectedPage = Items.First(i => i.Id == (HasProject ? InfoPageId : NewPageId));
        OnPropertyChanged(string.Empty);
        IsOpen = true;
    }

    /// <summary>Esc or the back arrow.</summary>
    [RelayCommand]
    private void Close() => IsOpen = false;

    /// <summary>New ▸ Empty project.</summary>
    [RelayCommand]
    private void NewEmptyProject() => Run(_session.NewProjectCommand);

    /// <summary>Recent ▸ a project folder.</summary>
    [RelayCommand]
    private void OpenRecent(string folder)
    {
        IsOpen = false;
        _session.OpenRecentCommand.Execute(folder);
    }

    partial void OnSelectedPageChanged(BackstageItemViewModel? oldValue, BackstageItemViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }

        OnPropertyChanged(nameof(IsInfoPage));
        OnPropertyChanged(nameof(IsNewPage));
        OnPropertyChanged(nameof(IsRecentPage));
        OnPropertyChanged(nameof(IsExportPage));
    }

    private BackstageItemViewModel CreateItem(RibbonItemSpec? definition)
    {
        if (definition is null)
        {
            return BackstageItemViewModel.Separator();
        }

        var id = definition.Id;
        var label = RibbonStrings.Get(definition.LabelKey);
        BackstageItemViewModel? page = null;
        return id switch
        {
            InfoPageId or NewPageId or RecentPageId => page = BackstageItemViewModel.Page(id, label, definition.Icon, new RelayCommand(() => SelectedPage = page)),
            "SH-FILE-03" => BackstageItemViewModel.Action(id, label, definition.Icon, new RelayCommand(() => Run(_session.OpenProjectCommand))),
            "SH-FILE-05" => BackstageItemViewModel.Action(id, label, definition.Icon, new RelayCommand(() => Run(_session.SaveProjectCommand))),
            "SH-FILE-06" => BackstageItemViewModel.Action(id, label, definition.Icon, new RelayCommand(() => Run(_session.SaveProjectAsCommand))),
            ExportPageId when _runCommand is not null => page = BackstageItemViewModel.Page(id, label, definition.Icon, new RelayCommand(() => SelectedPage = page)),
            "SH-FILE-10" when _runCommand is not null => BackstageItemViewModel.Action(id, label, definition.Icon, new RelayCommand(() => RunTyped("PRINT"))),
            "SH-FILE-11" => BackstageItemViewModel.Action(id, label, definition.Icon, new RelayCommand(() => Raise(SettingsRequested))),
            "SH-FILE-12" => BackstageItemViewModel.Action(id, label, definition.Icon, new RelayCommand(() => Raise(ExitRequested))),
            _ => BackstageItemViewModel.Later(id, label, definition.Icon,
                Strings.RibbonNotAvailableYet.Replace("{0}", definition.AvailableIn, StringComparison.Ordinal)),
        };
    }

    /// <summary>Closes the backstage first, so a dialog the command opens is not hidden behind it.</summary>
    private void Run(ICommand command)
    {
        IsOpen = false;
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private RelayCommand? Typed(string command) => _runCommand is null ? null : new RelayCommand(() => RunTyped(command));

    private void RunTyped(string command)
    {
        IsOpen = false;
        _runCommand?.Invoke(command);
    }

    private void Raise(EventHandler? handler)
    {
        IsOpen = false;
        handler?.Invoke(this, EventArgs.Empty);
    }
}
