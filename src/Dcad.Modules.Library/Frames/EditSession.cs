// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// One named change of a thing being edited (a plot frame, a title block - as <c>IPartEdit</c> is for a part): what Undo says and how
/// it turns the state into the next one. Every screen - fields, a tool on the canvas, a wizard - only makes edits, so a workflow changes
/// by changing a screen, never the rules.
/// </summary>
public interface IEdit<T>
{
    string Description { get; }

    /// <summary>The state after the change; an equal state when there is nothing to change.</summary>
    T Apply(T state);
}

/// <summary>An edit made of a function.</summary>
public class Edit<T>(string description, Func<T, T> apply) : IEdit<T>
{
    public string Description { get; } = description;

    public T Apply(T state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return apply(state);
    }
}

/// <summary>What a screen needs of an edit session whatever it edits: the history, dirty, read-only, and when it changes.</summary>
public interface IEditSession
{
    event EventHandler? Changed;

    bool IsReadOnly { get; }

    bool IsDirty { get; }

    bool CanUndo { get; }

    bool CanRedo { get; }

    string? UndoDescription { get; }

    string? RedoDescription { get; }

    void Undo();

    void Redo();
}

/// <summary>
/// The editing of one immutable thing apart from every screen (CR-35): the state as it is, the one it was opened or last saved as, an undo
/// / redo stack of named <see cref="IEdit{T}"/>s, read-only and new. The editor tab, a test and a later wizard all drive the same session.
/// <typeparamref name="T"/> is a record: equal states are equal values, so an edit that changes nothing is no step.
/// </summary>
public class EditSession<T> : IEditSession
    where T : class
{
    /// <summary>Steps kept for undo.</summary>
    public const int UndoLimit = 100;

    private readonly LinkedList<(IEdit<T> Edit, T State)> _undo = new();
    private readonly Stack<(IEdit<T> Edit, T State)> _redo = new();

    /// <param name="state">The thing as it is now (or as a new one starts).</param>
    /// <param name="readOnly">Nothing can be edited (a place that cannot be written to).</param>
    /// <param name="isNew">Not saved yet: dirty from the start.</param>
    public EditSession(T state, bool readOnly = false, bool isNew = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
        Baseline = state;
        IsReadOnly = readOnly;
        IsNew = isNew;
    }

    /// <summary>Raised after every change of the state, the history or the saved state.</summary>
    public event EventHandler? Changed;

    public T State { get; private set; }

    /// <summary>The state as opened, or as last saved.</summary>
    public T Baseline { get; private set; }

    public bool IsReadOnly { get; }

    public bool IsNew { get; private set; }

    public bool IsDirty => IsNew || !State.Equals(Baseline);

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public string? UndoDescription => _undo.Last?.Value.Edit.Description;

    public string? RedoDescription => _redo.TryPeek(out var next) ? next.Edit.Description : null;

    /// <summary>Applies an edit as one undo step; false when the session is read-only or the edit changes nothing.</summary>
    public bool Apply(IEdit<T> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (IsReadOnly)
        {
            return false;
        }

        var next = edit.Apply(State);
        if (next.Equals(State))
        {
            return false;
        }

        _undo.AddLast((edit, State));
        if (_undo.Count > UndoLimit)
        {
            _undo.RemoveFirst();
        }

        _redo.Clear();
        State = next;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Undo()
    {
        if (_undo.Last is not { } last)
        {
            return;
        }

        _undo.RemoveLast();
        _redo.Push((last.Value.Edit, State));
        State = last.Value.State;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        if (!_redo.TryPop(out var next))
        {
            return;
        }

        _undo.AddLast((next.Edit, State));
        State = next.State;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The thing has been written: it is the baseline now, and no longer new. The history stays, so Undo still works.</summary>
    public void MarkSaved()
    {
        Baseline = State;
        IsNew = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
