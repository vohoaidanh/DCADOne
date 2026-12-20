// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// The editing of one component, apart from every screen (D-76, D-90): the draft (the part and the symbols it draws
/// itself, <see cref="ComponentDraft"/>), the baseline it was opened or last saved as, an undo / redo stack of named
/// <see cref="IPartEdit"/>s, the live checks, and the save through a target and its steps (D-77). The editor, the
/// Library Manager's in-place edit and a wizard all drive the same session (D-80), so a workflow changes by changing a
/// screen.
/// </summary>
public sealed class PartEditSession
{
    /// <summary>Steps kept for undo (PE-02).</summary>
    public const int UndoLimit = 100;

    // Each entry: the edit and the draft to go back (or forward) to.
    private readonly LinkedList<(IPartEdit Edit, ComponentDraft State)> _undo = new();
    private readonly Stack<(IPartEdit Edit, ComponentDraft State)> _redo = new();
    private readonly IReadOnlyList<IPartCheckSource> _checkSources;
    private IReadOnlyList<PartCheck>? _checks;
    private IReadOnlyList<string>? _changes;

    /// <param name="part">The part as it is now (or as a new part starts).</param>
    /// <param name="target">Where it is saved: a library or the project.</param>
    /// <param name="isNew">A part not saved yet: dirty from the start, and its id may still follow maker and number.</param>
    /// <param name="checkSources">More checks than the validator's (category property sets, the library's pre-checks).</param>
    public PartEditSession(Part part, IPartSaveTarget target, bool isNew = false, IEnumerable<IPartCheckSource>? checkSources = null)
        : this(new ComponentDraft(part ?? throw new ArgumentNullException(nameof(part))), target, isNew, checkSources)
    {
    }

    /// <param name="draft">The part with the symbols it owns (a new part made from a type, a copy with its drawings).</param>
    public PartEditSession(ComponentDraft draft, IPartSaveTarget target, bool isNew = false, IEnumerable<IPartCheckSource>? checkSources = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(target);
        State = draft;
        BaselineState = isNew ? draft with { Symbols = ValueDictionary<SymbolRef, LibrarySymbol>.Empty } : draft;
        Target = target;
        IsNew = isNew;
        _checkSources = [.. checkSources ?? []];
    }

    /// <summary>Raised after every change of the draft, the history or the saved state.</summary>
    public event EventHandler? Changed;

    /// <summary>The whole draft: the part and the symbols it owns.</summary>
    public ComponentDraft State { get; private set; }

    /// <summary>The draft as opened, or as last saved.</summary>
    public ComponentDraft BaselineState { get; private set; }

    public Part Draft => State.Part;

    /// <summary>The part as opened, or as last saved.</summary>
    public Part Baseline => BaselineState.Part;

    /// <summary>The symbols this component draws itself (D-86), by id.</summary>
    public ValueDictionary<SymbolRef, LibrarySymbol> Symbols => State.Symbols;

    public IPartSaveTarget Target { get; private set; }

    public bool IsNew { get; private set; }

    /// <summary>Nothing can be edited (a read-only library, PE-01); Duplicate to edit is the way out.</summary>
    public bool IsReadOnly => Target.IsReadOnly;

    public bool IsDirty => IsNew || !State.Equals(BaselineState);

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public string? UndoDescription => _undo.Last?.Value.Edit.Description;

    public string? RedoDescription => _redo.TryPeek(out var next) ? next.Edit.Description : null;

    /// <summary>What is wrong (errors stop the save) and what is missing for Complete (warnings), for the draft.</summary>
    public IReadOnlyList<PartCheck> Checks => _checks ??= CheckDraft?.Invoke(State) ?? PartChecks.Of(State, _checkSources);

    /// <summary>The checks of a draft that is not a part (a symbol on its own), in place of a part's.</summary>
    public Func<ComponentDraft, IReadOnlyList<PartCheck>>? CheckDraft { get; init; }

    public bool HasErrors => Checks.Any(c => c.Severity == PartCheckSeverity.Error);

    /// <summary>Applies an edit as one undo step; false when the session is read-only or the edit changes nothing.</summary>
    public bool Apply(IPartEdit edit)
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
        SetState(next);
        return true;
    }

    /// <summary>
    /// D-93 *Changes*: the steps between the saved state and the draft, oldest first, read once per change. Edits after the
    /// save are listed as they are; when Undo went back past the save, the steps taken back are listed as undone. When the
    /// saved state left the history (an edit after such an Undo, the undo limit), every step still kept is listed. A new
    /// part lists every step; a draft equal to the saved one lists none.
    /// </summary>
    public IReadOnlyList<string> ChangesSinceSave => _changes ??= TraceChanges();

    public void Undo()
    {
        if (_undo.Last is not { } last)
        {
            return;
        }

        _undo.RemoveLast();
        _redo.Push((last.Value.Edit, State));
        SetState(last.Value.State);
    }

    public void Redo()
    {
        if (!_redo.TryPop(out var next))
        {
            return;
        }

        _undo.AddLast((next.Edit, State));
        SetState(next.State);
    }

    /// <summary>Saves the draft: each step in order (any may stop the save and say why), then the target with the
    /// symbols that changed. On success the saved draft becomes the baseline; the history is kept.</summary>
    public async Task<PartSaveResult> SaveAsync(IEnumerable<IPartSaveStep>? steps = null)
    {
        if (IsReadOnly)
        {
            return PartSaveResult.Stopped(LibraryStrings.ReadOnlyLibrary);
        }

        var context = new PartSaveContext(Draft, IsNew ? null : Baseline, Target) { Symbols = State.ChangedSince(BaselineState) };
        foreach (var step in steps ?? [new ChecksStep()])
        {
            var result = await step.RunAsync(context, this).ConfigureAwait(true);
            if (!result.Succeeded)
            {
                return result;
            }
        }

        var outcome = Target.Save(Draft, context.Previous, context.Symbols);
        if (!outcome.Succeeded)
        {
            return PartSaveResult.Stopped(outcome.Error ?? string.Empty);
        }

        BaselineState = State.WithPart(outcome.Saved ?? Draft);
        State = BaselineState;
        IsNew = false;
        _checks = null;
        _changes = null;
        Changed?.Invoke(this, EventArgs.Empty);
        return PartSaveResult.Saved(Baseline) with { SymbolCount = context.Symbols.Count };
    }

    /// <summary>Save as (PE-03, LB-09): the draft under a new id goes to another target; the session then edits that one,
    /// unsaved, with a fresh history.</summary>
    public void Retarget(IPartSaveTarget target, Part asNew) =>
        Retarget(target, State.WithPart(asNew ?? throw new ArgumentNullException(nameof(asNew))));

    /// <inheritdoc cref="Retarget(IPartSaveTarget, Part)"/>
    public void Retarget(IPartSaveTarget target, ComponentDraft asNew)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(asNew);
        Target = target;
        IsNew = true;
        _undo.Clear();
        _redo.Clear();
        BaselineState = asNew with { Symbols = ValueDictionary<SymbolRef, LibrarySymbol>.Empty };
        SetState(asNew);
    }

    private void SetState(ComponentDraft next)
    {
        State = next;
        _checks = null;
        _changes = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // The history holds the very draft objects it went through, so the saved state is found by reference (cheap); the one
    // full comparison is IsDirty's.
    private List<string> TraceChanges()
    {
        if (!IsDirty)
        {
            return [];
        }

        var steps = new List<string>();
        var after = State;
        for (var node = _undo.Last; node is not null && !ReferenceEquals(after, BaselineState); node = node.Previous)
        {
            steps.Add(node.Value.Edit.Description);
            after = node.Value.State;
        }

        steps.Reverse();
        if (ReferenceEquals(after, BaselineState) || IsNew)
        {
            return steps;
        }

        var undone = new List<string>();
        foreach (var (edit, state) in _redo)
        {
            undone.Add(LibraryStrings.Format(LibraryStrings.ChangeUndone, edit.Description));
            if (ReferenceEquals(state, BaselineState))
            {
                return undone;
            }
        }

        return steps;
    }
}
