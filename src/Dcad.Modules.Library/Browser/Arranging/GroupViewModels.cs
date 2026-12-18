// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;

namespace Dcad.Modules.Library.Browser.Arranging;

/// <summary>A group in a list: indented by its depth, named in full by its path.</summary>
public sealed record GroupChoice(SymbolGroupId Id, string Name, int Depth, string Path);

/// <summary>A parent to choose; no id is the top.</summary>
public sealed record ParentChoice(SymbolGroupId? Id, string Path)
{
    public override string ToString() => Path;
}

/// <summary>CR-41: a symbol group in the inspector - its names and the group it stands in; what a library above decides is greyed.</summary>
public sealed partial class GroupPanelViewModel : ObservableObject
{
    private readonly (string En, string Vi, SymbolGroupId? Parent) _was;
    private readonly Action<GroupPanelViewModel> _commit;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private string _nameEn;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private string _nameVi;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private ParentChoice? _parent;

    /// <param name="id">Null for a group not made yet.</param>
    public GroupPanelViewModel(SymbolGroupId? id, string nameEn, string nameVi, IEnumerable<GroupChoice> parents, SymbolGroupId? parent, Action<GroupPanelViewModel> commit)
    {
        ArgumentNullException.ThrowIfNull(parents);
        IsNew = id is null;
        Id = id ?? default;
        Title = IsNew ? LibraryStrings.NewGroup : nameEn;
        _was = (nameEn, nameVi, parent);
        _nameEn = nameEn;
        _nameVi = nameVi;
        _commit = commit;
        Parents = [new ParentChoice(null, LibraryStrings.GroupTopLevel), .. parents.Select(p => new ParentChoice(p.Id, p.Path))];
        _parent = Parents.FirstOrDefault(p => p.Id == parent) ?? Parents[0];
    }

    public bool IsNew { get; }

    public SymbolGroupId Id { get; }

    public string Title { get; }

    public string IdText => Id.Value;

    public IReadOnlyList<ParentChoice> Parents { get; }

    public bool CanNameEn { get; init; } = true;

    public bool CanNameVi { get; init; } = true;

    public bool CanMove { get; init; } = true;

    /// <summary>Which library decides what is greyed; null when none does.</summary>
    public string? Note { get; init; }

    public bool HasNote => Note is not null;

    public string ApplyText => IsNew ? LibraryStrings.CreateGroup : LibraryStrings.ApplyGroup;

    public string RemoveText { get; init; } = string.Empty;

    public bool CanRemove { get; init; }

    /// <summary>A name is needed only where one was or the group is new: a group named in Vietnamese alone can still be moved.</summary>
    private bool CanApply() => (NameEn.Trim().Length > 0 || (!IsNew && _was.En.Length == 0))
        && (IsNew || NameEn.Trim() != _was.En || (NameVi.Trim() != _was.Vi && NameVi.Trim().Length > 0) || Parent?.Id != _was.Parent);

    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply() => _commit(this);
}

/// <summary>CR-41 *Move to group…*: the group, this symbol or its whole type, and the library that will say so.</summary>
public sealed partial class MoveToGroupViewModel : ObservableObject
{
    private readonly Func<ArrangeTarget, bool, string?> _refusal;
    private readonly Action<MoveToGroupViewModel?> _done;
    private readonly SymbolGroupId _from;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveCommand))]
    private GroupChoice? _group;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Refusal), nameof(IsRefused))]
    [NotifyCanExecuteChangedFor(nameof(MoveCommand))]
    private bool _wholeType;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Refusal), nameof(IsRefused))]
    [NotifyCanExecuteChangedFor(nameof(MoveCommand))]
    private ArrangeTarget? _target;

    public MoveToGroupViewModel(
        string title, string wholeTypeText, IReadOnlyList<GroupChoice> groups, SymbolGroupId from, IReadOnlyList<ArrangeTarget> targets,
        Func<ArrangeTarget, bool, string?> refusal, Action<MoveToGroupViewModel?> done)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(targets);
        Title = title;
        WholeTypeText = wholeTypeText;
        Groups = groups;
        Targets = targets;
        _from = from;
        _refusal = refusal;
        _done = done;
        _group = groups.FirstOrDefault(g => g.Id == from);
        _target = targets[0];
    }

    public string Title { get; }

    public string WholeTypeText { get; }

    public IReadOnlyList<GroupChoice> Groups { get; }

    public IReadOnlyList<ArrangeTarget> Targets { get; }

    /// <summary>Why the library chosen cannot decide it; null when it can.</summary>
    public string? Refusal => Target is { } target ? _refusal(target, WholeType) : null;

    public bool IsRefused => Refusal is not null;

    private bool CanMove() => Group is { } group && Target is not null && Refusal is null && (WholeType || group.Id != _from);

    [RelayCommand(CanExecute = nameof(CanMove))]
    private void Move() => _done(this);

    [RelayCommand]
    private void Cancel() => _done(null);
}
