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

    /// <summary>What can be undone, by description, the next to be undone first (a new list on every read).</summary>
    public IReadOnlyList<string> UndoSteps => [.. _undo.Reverse().Select(entry => entry.Description)];

    /// <summary>What can be redone, by description, the next to be redone first (a new list on every read).</summary>
    public IReadOnlyList<string> RedoSteps => [.. _redo.Select(entry => entry.Description)];

    /// <summary>Applies the command; a result that breaks a document invariant is rejected, whatever the command's type. Rejected commands and commands that change nothing leave history untouched.</summary>
    public CommandResult Execute(IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Run(command, merge: false);
    }

    /// <summary>Applies the command as part of the last undo step (SE-06: nudges in a row undo together), so undo goes
    /// back to where that step began. A result that returns there leaves no step behind; a rejected command leaves the
    /// step as it was. With no history it is a step of its own.</summary>
    public CommandResult ExecuteMerged(IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Run(command, merge: true);
    }

    private CommandResult Run(IDocumentCommand command, bool merge)
    {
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

        if (merge && _undo.Last is { } last)
        {
            if (ChangeSet.Compute(last.Value.Before, result.Document).IsEmpty)
            {
                _undo.RemoveLast();
            }
            else
            {
                last.Value = new HistoryEntry(last.Value.Before, result.Document, DescriptionOf(command));
            }
        }
        else
        {
            _undo.AddLast(new HistoryEntry(before, result.Document, DescriptionOf(command)));
            if (_undo.Count > UndoLimit)
            {
                _undo.RemoveFirst();
            }
        }

        _redo.Clear();
        Current = result.Document;
        DocumentChanged?.Invoke(this, new DocumentChangedEventArgs(before, Current, changes, DocumentChangeKind.Execute, DescriptionOf(command)));
        return result;
    }

    public bool Undo() => Undo(1) > 0;

    public bool Redo() => Redo(1) > 0;

    /// <summary>Undoes up to <paramref name="steps"/> steps as one change: the same snapshot and history as undoing them one
    /// at a time, but <see cref="DocumentChanged"/> is raised once, with the net change, described by the last step taken.</summary>
    /// <returns>The steps undone; nothing is raised when there were none.</returns>
    public int Undo(int steps)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        HistoryEntry? last = null;
        var done = 0;
        for (; done < steps && _undo.Last is { } node; done++)
        {
            _undo.RemoveLast();
            _redo.Push(node.Value);
            last = node.Value;
        }

        if (last is not null)
        {
            Switch(last.Before, DocumentChangeKind.Undo, last.Description);
        }

        return done;
    }

    /// <summary>Redoes up to <paramref name="steps"/> steps as one change, like <see cref="Undo(int)"/>.</summary>
    /// <returns>The steps redone; nothing is raised when there were none.</returns>
    public int Redo(int steps)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(steps, 1);
        HistoryEntry? last = null;
        var done = 0;
        for (; done < steps && _redo.TryPop(out var entry); done++)
        {
            _undo.AddLast(entry);
            last = entry;
        }

        if (last is not null)
        {
            Switch(last.After, DocumentChangeKind.Redo, last.Description);
        }

        return done;
    }

    private void Switch(ProjectDocument target, DocumentChangeKind kind, string description)
    {
        var before = Current;
        Current = target;
        DocumentChanged?.Invoke(this, new DocumentChangedEventArgs(before, target, ChangeSet.Compute(before, target), kind, description));
    }

    /// <summary>DP-G4: the words of an undo step in the user's language (the shell's table, by the command's
    /// <see cref="IDocumentCommand.DescriptionKey"/>); null, or null from it, = the command's English
    /// <see cref="IDocumentCommand.Description"/>.</summary>
    public Func<IDocumentCommand, string?>? Describe { get; set; }

    private string DescriptionOf(IDocumentCommand command) => Describe?.Invoke(command) ?? command.Description;

    private sealed record HistoryEntry(ProjectDocument Before, ProjectDocument After, string Description);
}
