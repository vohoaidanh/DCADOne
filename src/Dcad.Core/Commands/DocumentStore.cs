// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands;

/// <summary>
/// Holds the current snapshot and the undo/redo history (snapshots, ADR 0005). Not thread-safe: use it from
/// the UI thread; hand snapshots to background work instead.
/// </summary>
public sealed class DocumentStore
{
    private readonly LinkedList<HistoryEntry> _undo = new();
    private readonly Stack<HistoryEntry> _redo = new();

    public DocumentStore(ProjectDocument initial, CommandContext context, int undoLimit = 200)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfLessThan(undoLimit, 1);
        Current = initial;
        Context = context;
        UndoLimit = undoLimit;
    }

    public event EventHandler<DocumentChangedEventArgs>? DocumentChanged;

    public ProjectDocument Current { get; private set; }

    public CommandContext Context { get; }

    public int UndoLimit { get; }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public string? UndoDescription => _undo.Last?.Value.Description;

    public string? RedoDescription => _redo.Count > 0 ? _redo.Peek().Description : null;

    /// <summary>Applies the command; a result that breaks a document invariant is rejected, whatever the command's type. Rejected commands and commands that change nothing leave history untouched.</summary>
    public CommandResult Execute(IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        // Built-in commands validate themselves; anything else is validated here, the single entry point of every change.
        var result = (command as DocumentCommand ?? new ValidatedCommand(command)).Apply(Current, Context);
        if (!result.Succeeded)
        {
            return result;
        }

        var before = Current;
        var changes = ChangeSet.Compute(before, result.Document);
        if (changes.IsEmpty)
        {
            return result;
        }

        _undo.AddLast(new HistoryEntry(before, result.Document, command.Description));
        if (_undo.Count > UndoLimit)
        {
            _undo.RemoveFirst();
        }

        _redo.Clear();
        Current = result.Document;
        DocumentChanged?.Invoke(this, new DocumentChangedEventArgs(before, Current, changes, DocumentChangeKind.Execute, command.Description));
        return result;
    }

    public bool Undo()
    {
        if (_undo.Last is not { } node)
        {
            return false;
        }

        _undo.RemoveLast();
        _redo.Push(node.Value);
        Switch(node.Value.Before, DocumentChangeKind.Undo, node.Value.Description);
        return true;
    }

    public bool Redo()
    {
        if (!_redo.TryPop(out var entry))
        {
            return false;
        }

        _undo.AddLast(entry);
        Switch(entry.After, DocumentChangeKind.Redo, entry.Description);
        return true;
    }

    private void Switch(ProjectDocument target, DocumentChangeKind kind, string description)
    {
        var before = Current;
        Current = target;
        DocumentChanged?.Invoke(this, new DocumentChangedEventArgs(before, target, ChangeSet.Compute(before, target), kind, description));
    }

    private sealed record HistoryEntry(ProjectDocument Before, ProjectDocument After, string Description);
}
