// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.ComponentModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Dcad.App.ViewModels;

/// <summary>
/// The Welcome page (SH-19), shown while no project is open: New project, Open, the recent projects (click to open) and
/// the user guide link. It runs the session's own commands, the same ones File ▸ New / Open / Recent run.
/// </summary>
public sealed partial class WelcomeViewModel : ObservableObject
{
    private readonly ProjectSessionViewModel _session;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecent))]
    private IReadOnlyList<RecentProjectItem> _recent;

    public WelcomeViewModel(ProjectSessionViewModel session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _recent = ToItems(session.RecentProjects);
        session.PropertyChanged += OnSessionChanged;
    }

    public bool HasRecent => Recent.Count > 0;

    [RelayCommand]
    private void NewProject() => Run(_session.NewProjectCommand, null);

    [RelayCommand]
    private void OpenProject() => Run(_session.OpenProjectCommand, null);

    [RelayCommand]
    private void OpenRecent(string folder) => Run(_session.OpenRecentCommand, folder);

    private static void Run(ICommand command, object? parameter)
    {
        if (command.CanExecute(parameter))
        {
            command.Execute(parameter);
        }
    }

    private static List<RecentProjectItem> ToItems(IReadOnlyList<string> folders) =>
        [.. folders.Select(f => new RecentProjectItem(Path.GetFileName(Path.TrimEndingDirectorySeparator(f)), f))];

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ProjectSessionViewModel.RecentProjects) or null or "")
        {
            Recent = ToItems(_session.RecentProjects);
        }
    }
}

/// <summary>One recent project on the Welcome page: its folder name and full path.</summary>
public sealed record RecentProjectItem(string Name, string Folder);
