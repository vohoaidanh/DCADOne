// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// The editing of one part, apart from every screen (D-76): the draft (an immutable <see cref="Part"/>), the baseline it
/// was opened or last saved as, an undo / redo stack of named <see cref="IPartEdit"/>s, the live checks, and the save
/// through a target and its steps (D-77). The part editor, the Library Manager's in-place edit and a wizard all drive
/// the same session (D-80), so a workflow changes by changing a screen.
/// </summary>
public sealed class PartEditSession
{
    /// <summary>Steps kept for undo (PE-02).</summary>
    public const int UndoLimit = 100;

    // Each entry: the edit and the draft to go back (or forward) to.
    private readonly LinkedList<(IPartEdit Edit, Part State)> _undo = new();
    private readonly Stack<(IPartEdit Edit, Part State)> _redo = new();
    private readonly IReadOnlyList<IPartCheckSource> _checkSources;
    private IReadOnlyList<PartCheck>? _checks;

    /// <param name="part">The part as it is now (or as a new part starts).</param>
    /// <param name="target">Where it is saved: a library or the project.</param>
    /// <param name="isNew">A part not saved yet: dirty from the start, and its id may still follow maker and number.</param>
    /// <param name="checkSources">More checks than the validator's (category property sets, the library's pre-checks).</param>
    public PartEditSession(Part part, IPartSaveTarget target, bool isNew = false, IEnumerable<IPartCheckSource>? checkSources = null)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(target);
        Draft = part;
        Baseline = part;
        Target = target;
        IsNew = isNew;
        _checkSources = [.. checkSources ?? []];
    }

    /// <summary>Raised after every change of the draft, the history or the saved state.</summary>
    public event EventHandler? Changed;

    public Part Draft { get; private set; }

    /// <summary>The part as opened, or as last saved.</summary>
    public Part Baseline { get; private set; }

    public IPartSaveTarget Target { get; private set; }

    public bool IsNew { get; private set; }

    /// <summary>Nothing can be edited (a read-only library, PE-01); Duplicate to edit is the way out.</summary>
    public bool IsReadOnly => Target.IsReadOnly;

    public bool IsDirty => IsNew || !Draft.Equals(Baseline);

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public string? UndoDescription => _undo.Last?.Value.Edit.Description;

    public string? RedoDescription => _redo.TryPeek(out var next) ? next.Edit.Description : null;

    /// <summary>What is wrong (errors stop the save) and what is missing for Complete (warnings), for the draft.</summary>
    public IReadOnlyList<PartCheck> Checks => _checks ??= PartChecks.Of(Draft, _checkSources);

    public bool HasErrors => Checks.Any(c => c.Severity == PartCheckSeverity.Error);

    /// <summary>Applies an edit as one undo step; false when the session is read-only or the edit changes nothing.</summary>
    public bool Apply(IPartEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (IsReadOnly)
        {
            return false;
        }

        var next = edit.Apply(Draft);
        if (next.Equals(Draft))
        {
            return false;
        }

        _undo.AddLast((edit, Draft));
        if (_undo.Count > UndoLimit)
        {
            _undo.RemoveFirst();
        }

        _redo.Clear();
        SetDraft(next);
        return true;
    }

    public void Undo()
    {
        if (_undo.Last is not { } last)
        {
            return;
        }

        _undo.RemoveLast();
        _redo.Push((last.Value.Edit, Draft));
        SetDraft(last.Value.State);
    }

    public void Redo()
    {
        if (!_redo.TryPop(out var next))
        {
            return;
        }

        _undo.AddLast((next.Edit, Draft));
        SetDraft(next.State);
    }

    /// <summary>Saves the draft: each step in order (any may stop the save and say why), then the target. On success the
    /// saved part becomes the baseline; the history is kept.</summary>
    public async Task<PartSaveResult> SaveAsync(IEnumerable<IPartSaveStep>? steps = null)
    {
        if (IsReadOnly)
        {
            return PartSaveResult.Stopped(LibraryStrings.ReadOnlyLibrary);
        }

        var context = new PartSaveContext(Draft, IsNew ? null : Baseline, Target);
        foreach (var step in steps ?? [new ChecksStep()])
        {
            var result = await step.RunAsync(context, this).ConfigureAwait(true);
            if (!result.Succeeded)
            {
                return result;
            }
        }

        var outcome = Target.Save(Draft, context.Previous);
        if (!outcome.Succeeded)
        {
            return PartSaveResult.Stopped(outcome.Error ?? string.Empty);
        }

        Baseline = outcome.Saved ?? Draft;
        Draft = Baseline;
        IsNew = false;
        _checks = null;
        Changed?.Invoke(this, EventArgs.Empty);
        return PartSaveResult.Saved(Baseline);
    }

    /// <summary>Save as (PE-03, LB-09): the draft under a new id goes to another target; the session then edits that one,
    /// unsaved, with a fresh history.</summary>
    public void Retarget(IPartSaveTarget target, Part asNew)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(asNew);
        Target = target;
        IsNew = true;
        _undo.Clear();
        _redo.Clear();
        Baseline = asNew;
        SetDraft(asNew);
    }

    private void SetDraft(Part next)
    {
        Draft = next;
        _checks = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
