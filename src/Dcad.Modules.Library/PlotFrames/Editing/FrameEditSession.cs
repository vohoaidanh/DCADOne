// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Modules.Library.PlotFrames.Editing;

/// <summary>
/// The editing of one plot frame, apart from every screen (CR-35, as <c>PartEditSession</c> is for a part): the frame as it is, the one
/// it was opened or last saved as, an undo / redo stack of named <see cref="IFrameEdit"/>s, and where it is saved. The editor tab, a
/// test and a later wizard all drive the same session.
/// </summary>
public sealed class FrameEditSession
{
    /// <summary>Steps kept for undo.</summary>
    public const int UndoLimit = 100;

    private readonly LinkedList<(IFrameEdit Edit, PlotFrame State)> _undo = new();
    private readonly Stack<(IFrameEdit Edit, PlotFrame State)> _redo = new();

    /// <param name="frame">The frame as it is now (or as a new one starts).</param>
    /// <param name="target">Where it is saved: a library or the project.</param>
    /// <param name="readOnly">Nothing can be edited (a place that cannot be written to).</param>
    /// <param name="isNew">A frame not saved yet: dirty from the start.</param>
    public FrameEditSession(PlotFrame frame, PlotFrameTarget target, bool readOnly = false, bool isNew = false)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(target);
        State = frame;
        Baseline = frame;
        Target = target;
        IsReadOnly = readOnly;
        IsNew = isNew;
    }

    /// <summary>Raised after every change of the frame, the history or the saved state.</summary>
    public event EventHandler? Changed;

    public PlotFrame State { get; private set; }

    /// <summary>The frame as opened, or as last saved.</summary>
    public PlotFrame Baseline { get; private set; }

    public PlotFrameTarget Target { get; }

    public bool IsReadOnly { get; }

    public bool IsNew { get; private set; }

    public bool IsDirty => IsNew || !State.Equals(Baseline);

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public string? UndoDescription => _undo.Last?.Value.Edit.Description;

    public string? RedoDescription => _redo.TryPeek(out var next) ? next.Edit.Description : null;

    /// <summary>Applies an edit as one undo step; false when the session is read-only or the edit changes nothing.</summary>
    public bool Apply(IFrameEdit edit)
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

    /// <summary>The frame has been written: it is the baseline now, and no longer new. The history stays, so Undo still works.</summary>
    public void MarkSaved()
    {
        Baseline = State;
        IsNew = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
