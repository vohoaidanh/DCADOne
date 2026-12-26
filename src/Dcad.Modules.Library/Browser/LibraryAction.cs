// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.Input;
using Dcad.Modules.Library.Catalog;

namespace Dcad.Modules.Library.Browser;

/// <summary>
/// One action of the Library Manager (LB-07). D-70: the toolbar, the row's context menu and the keys all read the one
/// action table of <see cref="LibraryManagerViewModel.Actions"/>, so moving an action between them is a flag, not code.
/// </summary>
public sealed class LibraryAction
{
    private readonly Func<LibraryEntry?> _selected;
    private readonly Func<LibraryEntry, bool> _canRun;
    private readonly Action<LibraryEntry> _run;
    private readonly bool _needsEntry;

    public LibraryAction(string id, string label, string? gesture, Func<LibraryEntry?> selected, Func<LibraryEntry, bool> canRun, Action<LibraryEntry> run,
        bool inToolbar = true, bool inMenu = true, EntryKind? kind = null, bool needsEntry = true)
    {
        Kind = kind;
        _needsEntry = needsEntry;
        Id = id;
        Label = label;
        Gesture = gesture;
        _selected = selected;
        _canRun = canRun;
        _run = run;
        InToolbar = inToolbar;
        InMenu = inMenu;
        Command = new RelayCommand(Run, CanRun);
    }

    /// <summary>The kind of entry the menu lists it for; null for both.</summary>
    public EntryKind? Kind { get; }

    public string Id { get; }

    public string Label { get; }

    /// <summary>The key that runs it (Avalonia's key gesture text), or null.</summary>
    public string? Gesture { get; }

    public string Tip => Gesture is null ? Label : $"{Label} ({Gesture})";

    public bool InToolbar { get; }

    public bool InMenu { get; }

    public IRelayCommand Command { get; }

    /// <summary>It is about the selected entry, or (New) about none.</summary>
    public bool CanRun() => !_needsEntry || (_selected() is { } entry && _canRun(entry));

    public void Run()
    {
        if (!_needsEntry)
        {
            _run(null!);
        }
        else if (_selected() is { } entry && _canRun(entry))
        {
            _run(entry);
        }
    }

    internal void Refresh() => Command.NotifyCanExecuteChanged();
}
