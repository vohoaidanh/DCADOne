// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.Core.Commands;

namespace Dcad.App.ViewModels;

/// <summary>
/// The History tab of the Properties panel (SH-29): the open project's steps, newest on top, undone ones above the current
/// one, and at the bottom the state before the oldest step kept. Clicking a row runs UNDO n / REDO n, the same route as the
/// Undo button: a running command ends, and the drawing changes once however far the click goes. Rows are only kept up to
/// date while the tab is shown (the undo limit may be thousands of steps).
/// </summary>
public sealed partial class HistoryViewModel : ObservableObject
{
    private readonly ProjectSessionViewModel _session;
    private readonly Action<string> _runCommand;
    private DocumentStore? _store;

    /// <summary>Whether the tab is on screen.</summary>
    [ObservableProperty]
    private bool _isShown;

    /// <param name="runCommand">Runs a command line, as if typed.</param>
    public HistoryViewModel(ProjectSessionViewModel session, Action<string> runCommand)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(runCommand);
        _session = session;
        _runCommand = runCommand;
        _session.PropertyChanged += OnSessionPropertyChanged;
        Attach(_session.Store);
    }

    /// <summary>The rows are up to date: the view shows the current one, wherever the change came from (Ctrl+Z, a new edit).</summary>
    public event EventHandler? Refreshed;

    /// <summary>The rows, newest on top.</summary>
    public ObservableCollection<HistoryStepViewModel> Steps { get; } = [];

    /// <summary>Where the current position is in <see cref="Steps"/>.</summary>
    public int CurrentIndex { get; private set; }

    partial void OnIsShownChanged(bool value) => Refresh();

    [RelayCommand]
    private void GoTo(HistoryStepViewModel step)
    {
        if (step.Offset != 0)
        {
            var command = step.Offset < 0 ? "UNDO" : "REDO";
            _runCommand(string.Create(CultureInfo.InvariantCulture, $"{command} {Math.Abs(step.Offset)}"));
        }
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            Attach(_session.Store);
        }
    }

    private void Attach(DocumentStore? store)
    {
        if (_store is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _store = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Steps.Clear(); // the rows belong to the project being left
        Refresh();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (!IsShown || _store is not { } store)
        {
            return;
        }

        var redo = store.RedoSteps;
        var undo = store.UndoSteps;
        var count = redo.Count + undo.Count + 1;

        // The first fill appends: inserting each row at the top would move all the others, thousands of times over.
        if (Steps.Count == 0)
        {
            for (var i = 0; i < count; i++)
            {
                Steps.Add(new HistoryStepViewModel());
            }
        }

        // Rows come and go at the top, where the newest steps are; the others stay and only change their text and position.
        while (Steps.Count > count)
        {
            Steps.RemoveAt(0);
        }

        while (Steps.Count < count)
        {
            Steps.Insert(0, new HistoryStepViewModel());
        }

        var row = 0;
        for (var i = redo.Count - 1; i >= 0; i--)
        {
            Set(Steps[row++], redo[i], i + 1);
        }

        for (var i = 0; i < undo.Count; i++)
        {
            Set(Steps[row++], undo[i], -i);
        }

        Set(Steps[row], Strings.HistoryStart, -undo.Count);
        CurrentIndex = redo.Count;
        Refreshed?.Invoke(this, EventArgs.Empty);
    }

    private static void Set(HistoryStepViewModel row, string description, int offset)
    {
        row.Description = description;
        row.Offset = offset;
    }
}
