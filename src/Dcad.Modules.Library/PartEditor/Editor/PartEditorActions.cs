// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.Input;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// One action of the part editor (D-78): the toolbar, the menus and the keys read this one table, so an action is added,
/// moved or rebound in one place. <see cref="Group"/> separates the toolbar's groups.
/// </summary>
public sealed class PartEditorAction
{
    private readonly Func<bool> _canRun;

    public PartEditorAction(string id, string label, string icon, int group, Func<bool> canRun, Func<Task> run, string? gesture = null)
    {
        Id = id;
        Label = label;
        Icon = icon;
        Group = group;
        Gesture = gesture;
        _canRun = canRun;
        Command = new AsyncRelayCommand(run, canRun);
    }

    public string Id { get; }

    public string Label { get; }

    /// <summary>A Material Symbols name, as the ribbon's.</summary>
    public string Icon { get; }

    public int Group { get; }

    /// <summary>The key shown in the tip ("Ctrl+S"); the shell routes Ctrl+S / Z / Y itself (D-81).</summary>
    public string? Gesture { get; }

    public string Tip => Gesture is null ? Label : $"{Label} ({Gesture})";

    public bool CanRun => _canRun();

    public AsyncRelayCommand Command { get; }

    public void Refresh() => Command.NotifyCanExecuteChanged();
}

/// <summary>The table of PE-03: Save, Save as, Place | Undo, Redo.</summary>
public static class PartEditorActions
{
    public static IReadOnlyList<PartEditorAction> All(PartEditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        return
        [
            new("save", LibraryStrings.EditorSave, "save", 0, () => !editor.IsReadOnly && editor.IsDirty, editor.SaveAsync, "Ctrl+S"),
            new("saveas", LibraryStrings.EditorSaveAs, "file_copy", 0, () => true, editor.SaveAsAsync),
            new("place", LibraryStrings.ActionPlace, "input", 0, () => editor.CanPlace, () =>
            {
                editor.Place();
                return Task.CompletedTask;
            }),
            new("undo", LibraryStrings.EditorUndo, "undo", 1, () => editor.CanUndo, () =>
            {
                editor.Undo();
                return Task.CompletedTask;
            }, "Ctrl+Z"),
            new("redo", LibraryStrings.EditorRedo, "redo", 1, () => editor.CanRedo, () =>
            {
                editor.Redo();
                return Task.CompletedTask;
            }, "Ctrl+Y"),
        ];
    }
}
