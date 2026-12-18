// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Sdk.Ui;

/// <summary>
/// Optional, for a document tab's content (or its data context) that keeps its own undo history - an editor of a library
/// part or symbol, not the project (PE-02, D-81). While that tab is active the shell's Undo / Redo (Ctrl+Z, Ctrl+Y, the
/// Quick Access buttons and their tips) act on it instead of the project.
/// </summary>
public interface IEditHistory
{
    /// <summary>False while the tab edits nothing of its own (the Library page outside *Arrange groups*, CR-41): Undo and Redo
    /// are the project's then. <see cref="HistoryChanged"/> says when it changes.</summary>
    bool IsEditing => true;

    bool CanUndo { get; }

    bool CanRedo { get; }

    /// <summary>What Undo would take back ("Add pin X1.4"); null when there is nothing.</summary>
    string? UndoDescription { get; }

    string? RedoDescription { get; }

    void Undo();

    void Redo();

    /// <summary>Raised whenever any of the above changes.</summary>
    event EventHandler? HistoryChanged;
}

/// <summary>
/// Optional, for a document tab's content (or its data context) that is saved on its own, not with the project (PE-02,
/// D-81). While the tab is active Ctrl+S saves it; closing the tab, the project or the app while it is dirty asks
/// "Save changes to …?" first.
/// </summary>
public interface ISaveableDocument
{
    /// <summary>False while the tab edits nothing of its own: Ctrl+S saves the project then.</summary>
    bool IsEditing => true;

    bool IsDirty { get; }

    /// <summary>Saves; false when it could not (it has said why) or the user cancelled a step of the save.</summary>
    Task<bool> SaveAsync();

    /// <summary>Raised when <see cref="IsDirty"/> changes.</summary>
    event EventHandler? DirtyChanged;
}
