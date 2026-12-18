// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Browser.Arranging;

/// <summary>A library the arrangement can be written to.</summary>
public sealed record ArrangeTarget(string Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>The inspector's *Where it is listed*.</summary>
/// <param name="InBase">dcad's own place, when a library of the user's says another.</param>
public sealed record SymbolPlaceInfo(string Group, string DecidedBy, bool IsCustom, string? InBase, string Insert);

/// <summary>
/// CR-41 (docs/ui/schematic/items/symbol-groups.md §3a): where symbols are listed, changed from the Library page. While
/// *Arrange groups* is on, changes gather over one library and are written together by Save; off, *Move to group…*, hide and reset
/// write one change at once. What a library above decides is refused and said, never written.
/// </summary>
public sealed partial class SymbolArrangingViewModel : ObservableObject
{
    private readonly ILibraryService _library;
    private readonly LibraryBrowserState _state;
    private readonly Action<string, bool> _say;
    private readonly Stack<(SymbolArrangement Before, string Text)> _undo = new();
    private readonly Stack<(SymbolArrangement After, string Text)> _redo = new();
    private SymbolArrangement? _arrangement;
    private bool _applying;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGroup))]
    private GroupPanelViewModel? _group;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMoving))]
    private MoveToGroupViewModel? _moving;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingRemoval), nameof(RemovalQuestion))]
    private SymbolGroupId? _pendingRemoval;

    [ObservableProperty]
    private string _status = string.Empty;

    /// <summary>Why the last change of the selected symbol was refused; null when it was not.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRefused))]
    private string? _refusal;

    /// <param name="say">Says a result on the page; true = an error.</param>
    public SymbolArrangingViewModel(ILibraryService library, LibraryBrowserState state, Action<string, bool> say)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(say);
        _library = library;
        _state = state;
        _say = say;
        _state.PropertyChanged += (_, e) => OnStateChanged(e.PropertyName);
    }

    /// <summary>Raised when the changes, the steps to undo or whether groups are being arranged may differ.</summary>
    public event EventHandler? ChangesChanged;

    /// <summary>The libraries that can be written, the highest first.</summary>
    public IReadOnlyList<ArrangeTarget> Targets =>
        [.. _library.Sources.Where(s => s is { Kind: LibrarySourceKind.User, Enabled: true, ReadOnly: false, Missing: false }).Select(s => new ArrangeTarget(s.Id, s.Name))];

    public bool IsActive => _arrangement is not null;

    public int Changes => _arrangement?.Changes ?? 0;

    public bool HasChanges => Changes > 0;

    public bool HasGroup => Group is not null;

    public bool HasMoving => Moving is not null;

    public bool IsRefused => Refusal is not null;

    public string SaveText => HasChanges ? LibraryStrings.Format(LibraryStrings.ArrangeSaveCount, Changes) : LibraryStrings.Save;

    public string LeaveText => HasChanges ? LibraryStrings.Discard : LibraryStrings.Close;

    /// <summary>The library written to can be changed until something is.</summary>
    public bool CanChangeTarget => !HasChanges;

    public ArrangeTarget? Target
    {
        get => Targets.FirstOrDefault(t => t.Id == _arrangement?.Target);
        set
        {
            if (value is not null && _arrangement is { } at && !HasChanges && value.Id != at.Target)
            {
                ClearHistory();
                Show(new SymbolArrangement(Layers(), value.Id));
                ShowGroup(_state.Scope.Category);
            }
        }
    }

    public bool HasPendingRemoval => PendingRemoval is not null;

    public string RemovalQuestion => PendingRemoval is { } group && Changing(group) is { } at
        ? LibraryStrings.Format(LibraryStrings.ArrangeRemoveQuestion, NameOf(group), at.PlacesIn(group)) : string.Empty;

    /// <summary>Where the selected symbol is listed; null for a part.</summary>
    public SymbolPlaceInfo? Place => _state.Selected is { Symbol: { } symbol } ? PlaceInfo(symbol) : null;

    /// <summary>Writes the changes over what the file says now; false when it could not (it has said why) and they stay.</summary>
    public bool TrySave()
    {
        if (_arrangement is not { } arrangement || !HasChanges)
        {
            return true;
        }

        var name = Target?.Name ?? arrangement.Target;
        var count = Changes;
        End(); // before the write: the reload that follows shows the libraries, not the changes
        var result = _library.EditSymbolGroups(arrangement.Target, arrangement.Apply);
        if (!result.Succeeded)
        {
            Show(arrangement);
            _state.IsArranging = true;
            Status = result.Error ?? string.Empty;
            _say(Status, true);
            return false;
        }

        _say(LibraryStrings.Format(LibraryStrings.ArrangeSaved, count, name), false);
        return true;
    }

    /// <summary>The libraries were read again: the changes are laid over what they say now.</summary>
    public void Rebase()
    {
        if (_arrangement is null)
        {
            return;
        }

        if (_arrangement.Over(Layers()) is not { } over || Targets.All(t => t.Id != over.Target))
        {
            End();
            _say(LibraryStrings.ArrangeLibraryGone, true);
            return;
        }

        ClearHistory(); // the steps before lie over the old content
        Show(over);
        ShowGroup(_state.Scope.Category);
    }

    /// <summary>A symbol dropped on a group, or chosen in the dialog; false when refused.</summary>
    public bool Move(LibrarySymbol symbol, SymbolGroupId group, bool wholeType = false, string? target = null)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        var type = FunctionTypes.ForSymbol(symbol);
        return Do(
            at => at.PlaceDecidedAbove(symbol, wholeType),
            at => wholeType ? at.MoveType(type, group, OfType(type).Select(s => s.Id)) : at.Move(symbol, group),
            LibraryStrings.Format(LibraryStrings.ArrangeMoved, wholeType ? TypeName(symbol) : NameOf(symbol), NameOf(group)),
            target);
    }

    public bool CanReset(LibrarySymbol symbol) => Current().PlaceOf(symbol).Source is { } source && CanWrite(source);

    /// <summary>The entry that places the symbol taken out of the library that says so.</summary>
    public void Reset(LibrarySymbol symbol)
    {
        var place = Current().PlaceOf(symbol);
        Do(_ => null, at => at.Reset(symbol), LibraryStrings.Format(LibraryStrings.ArrangeReset, place.ByType ? TypeName(symbol) : NameOf(symbol)), place.Source);
    }

    public bool CanHide(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return !Current().IsHidden(symbol.Id) && (IsActive || Targets.Count > 0);
    }

    /// <summary>Any library hides a symbol for all: it is offered again when the one that hides it can be written.</summary>
    public bool CanOffer(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return Current().HiddenBy(symbol.Id) is { } source && CanWrite(source);
    }

    public void Hide(LibrarySymbol symbol, bool hidden)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        Do(
            _ => null,
            at => at.Hide(symbol.Id, hidden),
            LibraryStrings.Format(hidden ? LibraryStrings.ArrangeHidden : LibraryStrings.ArrangeOffered, NameOf(symbol)),
            hidden ? null : Current().HiddenBy(symbol.Id));
    }

    public void OpenMove(LibrarySymbol symbol)
    {
        IReadOnlyList<ArrangeTarget> targets = Target is { } writing ? [writing] : Targets;
        if (targets.Count == 0)
        {
            _say(LibraryStrings.ArrangeNoLibrary, true);
            return;
        }

        Moving = new MoveToGroupViewModel(
            LibraryStrings.Format(LibraryStrings.MoveToGroupTitle, NameOf(symbol)),
            LibraryStrings.Format(LibraryStrings.MoveWholeType, TypeName(symbol), OfType(FunctionTypes.ForSymbol(symbol)).Count()),
            Choices(Current()),
            Current().PlaceOf(symbol).Group,
            targets,
            (target, wholeType) => On(target.Id).PlaceDecidedAbove(symbol, wholeType) is { } above ? Overruled(above, target.Id) : null,
            chosen =>
            {
                Moving = null;
                if (chosen is { Group: { } group, Target: { } target })
                {
                    Move(symbol, group.Id, chosen.WholeType, target.Id);
                }
            });
    }

    /// <summary>The group's names and parent in the inspector, while arranging; nothing for <c>null</c> or *Other*.</summary>
    public void ShowGroup(string? category) =>
        Group = _arrangement is { } at && SymbolGroupId.TryParse(category, out var id) && id != SymbolGroups.Other && at.Groups.All.TryGetValue(id, out var group)
            ? Panel(at, group)
            : null;

    [RelayCommand]
    private void Start()
    {
        if (IsActive)
        {
            return;
        }

        if (Targets is not [var first, ..])
        {
            _say(LibraryStrings.ArrangeNoLibrary, true);
            return;
        }

        Status = LibraryStrings.ArrangeHint;
        Show(new SymbolArrangement(Layers(), first.Id));
        _state.IsArranging = true;
        ShowGroup(_state.Scope.Category);
    }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public string? UndoText => CanUndo ? _undo.Peek().Text : null;

    public string? RedoText => CanRedo ? _redo.Peek().Text : null;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        var (before, text) = _undo.Pop();
        _redo.Push((_arrangement!, text));
        Show(before);
        ShowGroup(_state.Scope.Category);
        Status = LibraryStrings.Format(LibraryStrings.ArrangeUndone, text);
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        var (after, text) = _redo.Pop();
        _undo.Push((_arrangement!, text));
        Show(after);
        ShowGroup(_state.Scope.Category);
        Status = text;
    }

    /// <summary>Discard, or Close when nothing was changed.</summary>
    [RelayCommand]
    private void Leave()
    {
        End();
        _state.Index = _state.Index.Arranged(SymbolGroups.Of(_library.Catalog));
    }

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private void Save() => TrySave();

    /// <summary>CR-44: a group with this name, inside <paramref name="parent"/> (null: at the top). It keeps the name as the English one,
    /// which every language falls back to.</summary>
    public bool MakeGroup(string name, SymbolGroupId? parent)
    {
        ArgumentNullException.ThrowIfNull(name);
        return ChangeGroup(
            _ => null,
            at => at.Set(new SymbolGroup { Id = NewId(at, name), Names = ValueDictionary<string, string>.Empty.SetItem("en", name), Parent = parent, IsTopLevel = parent is null }),
            LibraryStrings.Format(LibraryStrings.ArrangeGroupMade, name));
    }

    /// <summary>CR-44: the group's name in the language shown.</summary>
    public bool RenameGroup(SymbolGroupId group, string name)
    {
        var language = Language == "vi" ? "vi" : "en";
        return ChangeGroup(
            at => at.NameDecidedAbove(group, language),
            at => at.Set(new SymbolGroup { Id = group, Names = ValueDictionary<string, string>.Empty.SetItem(language, name) }),
            LibraryStrings.Format(LibraryStrings.ArrangeGroupRenamed, NameOf(group), name));
    }

    /// <summary>CR-44: the group with all in it stands inside <paramref name="parent"/> (null: at the top).</summary>
    public bool MoveGroup(SymbolGroupId group, SymbolGroupId? parent) =>
        ChangeGroup(
            at => at.ParentDecidedAbove(group),
            at => at.Set(new SymbolGroup { Id = group, Parent = parent, IsTopLevel = parent is null }),
            LibraryStrings.Format(LibraryStrings.ArrangeMoved, NameOf(group), parent is { } inside ? NameOf(inside) : LibraryStrings.GroupTopLevel));

    /// <summary>Where a group can stand: the top, and every group but itself and those in it.</summary>
    public IReadOnlyList<ParentChoice> ParentsFor(SymbolGroupId group) =>
        [new ParentChoice(null, LibraryStrings.GroupTopLevel), .. Outside(Current(), group).Select(c => new ParentChoice(c.Id, c.Path))];

    public SymbolGroupId? ParentOf(SymbolGroupId group) => Current().All.GetValueOrDefault(group)?.Parent;

    public SymbolGroupId GroupOf(LibrarySymbol symbol) => Current().PlaceOf(symbol).Group;

    /// <summary>What taking the group away is called - removed when it is a library's own, else back to its default; null when no library
    /// that can be written says anything about it.</summary>
    public string? RemoveTextOf(SymbolGroupId group) =>
        Changing(group) is { } at ? at.IsOwn(group) ? LibraryStrings.RemoveGroup : LibraryStrings.ResetToDefault : null;

    [RelayCommand]
    private void AskRemoveGroup()
    {
        if (Group is { Id: var id })
        {
            AskRemove(id);
        }
    }

    /// <summary>Asks first when something stands in the group, and always when it would be written at once (no undo there).</summary>
    public void AskRemove(SymbolGroupId id)
    {
        if (Changing(id) is not { } at)
        {
            return;
        }

        if (at.IsOwn(id) && (!IsActive || at.PlacesIn(id) > 0))
        {
            PendingRemoval = id;
        }
        else
        {
            RemoveGroup(at, id);
        }
    }

    [RelayCommand]
    private void ConfirmRemoval()
    {
        if (PendingRemoval is { } id && Changing(id) is { } at)
        {
            PendingRemoval = null;
            RemoveGroup(at, id);
        }
    }

    [RelayCommand]
    private void CancelRemoval() => PendingRemoval = null;

    /// <summary>The group panel closed: the selected symbol is shown again.</summary>
    [RelayCommand]
    private void CloseGroup() => Group = null;

    private void RemoveGroup(SymbolArrangement at, SymbolGroupId id)
    {
        var own = at.IsOwn(id);
        Do(_ => null, a => a.Remove(id), LibraryStrings.Format(own ? LibraryStrings.ArrangeGroupRemoved : LibraryStrings.ArrangeGroupReset, NameOf(id)), at.Target);
        ShowGroup(own ? null : id.Value);
    }

    private void Commit(GroupPanelViewModel panel)
    {
        if (_arrangement is not { } at)
        {
            return;
        }

        var id = panel.Id;
        var was = at.Groups.All.GetValueOrDefault(id);
        var change = new SymbolGroup { Id = id };
        foreach (var (language, name) in new[] { ("en", panel.NameEn.Trim()), ("vi", panel.NameVi.Trim()) })
        {
            if (name.Length > 0 && name != was?.Names.GetValueOrDefault(language))
            {
                change = change with { Names = change.Names.SetItem(language, name) };
            }
        }

        if (panel.Parent?.Id != was?.Parent)
        {
            change = change with { Parent = panel.Parent?.Id, IsTopLevel = panel.Parent?.Id is null };
        }

        Do(_ => null, a => a.Set(change), LibraryStrings.Format(LibraryStrings.ArrangeGroupChanged, panel.NameEn.Trim()));
        ShowGroup(id.Value);
    }

    /// <summary>A change to a group, in the library chosen on the left when it can be written; a refusal is said on the page.</summary>
    private bool ChangeGroup(Func<SymbolArrangement, string?> decidedAbove, Func<SymbolArrangement, SymbolArrangement> change, string text)
    {
        var shown = IsActive ? null : Targets.FirstOrDefault(t => t.Id == _state.Scope.SourceId)?.Id;
        if (!Do(decidedAbove, change, text, shown))
        {
            if (Refusal is { } refusal)
            {
                Refusal = null;
                _say(refusal, true);
            }

            return false;
        }

        if (Group is { Id: var open })
        {
            ShowGroup(open.Value); // what its panel says may have changed
        }

        return true;
    }

    /// <summary>The library that can be written and says something about the group; while arranging only the one written to.</summary>
    private SymbolArrangement? Changing(SymbolGroupId group) =>
        (_arrangement is { } at ? [at] : Targets.Select(t => On(t.Id))).FirstOrDefault(a => a.IsChanged(group));

    /// <summary>While arranging the change joins the others; else it is written at once to <paramref name="target"/> (the highest
    /// library that can be written when null).</summary>
    private bool Do(Func<SymbolArrangement, string?> decidedAbove, Func<SymbolArrangement, SymbolArrangement> change, string text, string? target = null)
    {
        Refusal = null;
        if ((target ?? _arrangement?.Target ?? (Targets.Count > 0 ? Targets[0].Id : null)) is not { } to)
        {
            _say(LibraryStrings.ArrangeNoLibrary, true);
            return false;
        }

        var at = On(to);
        if (decidedAbove(at) is { } above)
        {
            Refusal = Overruled(above, to);
            return false;
        }

        var changed = change(at);
        if (_arrangement is { } before)
        {
            _undo.Push((before, text));
            _redo.Clear();
            Show(changed);
            Status = text;
            return true;
        }

        var result = _library.EditSymbolGroups(to, changed.Apply);
        _say(result.Succeeded ? text + " " + LibraryStrings.Format(LibraryStrings.SavedIn, SourceName(to)) : result.Error ?? string.Empty, !result.Succeeded);
        return result.Succeeded;
    }

    private void OnStateChanged(string? property)
    {
        if (_applying)
        {
            return;
        }

        switch (property)
        {
            case nameof(LibraryBrowserState.Selected):
                Group = null;
                Refusal = null;
                break;
            case nameof(LibraryBrowserState.Scope):
                ShowGroup(_state.Scope.Category); // after the list, which selects its first row of the new scope
                break;
            default:
                break;
        }

        if (property is nameof(LibraryBrowserState.Selected) or nameof(LibraryBrowserState.Index))
        {
            OnPropertyChanged(nameof(Place));
        }
    }

    private void Show(SymbolArrangement arrangement)
    {
        _arrangement = arrangement;
        _applying = true;
        _state.Index = _state.Index.Arranged(arrangement.Groups);
        _applying = false;
        Changed();
    }

    private void End()
    {
        _arrangement = null;
        ClearHistory();
        Group = null;
        PendingRemoval = null;
        Refusal = null;
        _state.IsArranging = false;
        Changed();
    }

    private void ClearHistory()
    {
        _undo.Clear();
        _redo.Clear();
    }

    private void Changed()
    {
        foreach (var name in (string[])[nameof(IsActive), nameof(Changes), nameof(HasChanges), nameof(SaveText), nameof(LeaveText), nameof(CanChangeTarget), nameof(Targets), nameof(Target), nameof(Place)])
        {
            OnPropertyChanged(name);
        }

        SaveCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        ChangesChanged?.Invoke(this, EventArgs.Empty);
    }

    private GroupPanelViewModel Panel(SymbolArrangement at, SymbolGroup group)
    {
        var parents = Outside(at.Groups, group.Id);
        var (en, vi, parent) = (at.NameDecidedAbove(group.Id, "en"), at.NameDecidedAbove(group.Id, "vi"), at.ParentDecidedAbove(group.Id));
        return new GroupPanelViewModel(group.Id, group.Names.GetValueOrDefault("en") ?? string.Empty, group.Names.GetValueOrDefault("vi") ?? string.Empty, parents, group.Parent, Commit)
        {
            CanNameEn = en is null,
            CanNameVi = vi is null,
            CanMove = parent is null,
            Note = (en ?? vi ?? parent) is { } decides ? LibraryStrings.Format(LibraryStrings.GroupDecidedAbove, SourceName(decides), SourceName(at.Target)) : null,
            RemoveText = at.IsOwn(group.Id) ? LibraryStrings.RemoveGroup : LibraryStrings.ResetToDefault,
            CanRemove = at.IsChanged(group.Id),
        };
    }

    private SymbolPlaceInfo PlaceInfo(LibrarySymbol symbol)
    {
        var now = Current();
        var place = now.PlaceOf(symbol);
        var bundled = _library.Sources.FirstOrDefault(s => s.Kind == LibrarySourceKind.Bundled)?.Id;
        var custom = place.Source is not null && place.Source != bundled;
        var below = custom && bundled is not null ? new SymbolGroups([_library.SymbolGroupsOf(bundled)]) : null;
        return new SymbolPlaceInfo(
            PathOf(now, place.Group),
            place.Source is null ? LibraryStrings.PlaceNobody
                : LibraryStrings.Format(place.ByType ? LibraryStrings.PlaceByType : LibraryStrings.PlaceBySymbol, SourceName(place.Source), TypeName(symbol)),
            custom,
            below is null ? null : PathOf(below, below.PlaceOf(symbol).Group),
            now.HiddenBy(symbol.Id) is { } hides ? LibraryStrings.Format(LibraryStrings.PlaceHiddenBy, SourceName(hides))
                : symbol.Palette ? LibraryStrings.PlaceOffered : LibraryStrings.PlaceByCommand);
    }

    private static string PathOf(SymbolGroups groups, SymbolGroupId id) => string.Join(" ▸ ", groups.Path(id).Select(g => g.NameIn(Language)));

    /// <summary>Where a group can stand: not inside itself, nor inside a group that stands in it.</summary>
    private static IEnumerable<GroupChoice> Outside(SymbolGroups groups, SymbolGroupId group) =>
        Choices(groups).Where(c => groups.Path(c.Id).All(g => g.Id != group));

    /// <summary>Every group but *Other*, in the tree's order.</summary>
    private static List<GroupChoice> Choices(SymbolGroups groups)
    {
        var choices = new List<GroupChoice>();
        Add(null, 0);
        return choices;

        void Add(SymbolGroupId? parent, int depth)
        {
            foreach (var group in groups.All.Values.Where(g => g.Parent == parent && g.Id != SymbolGroups.Other)
                .OrderBy(g => g.Order ?? int.MaxValue).ThenBy(g => g.NameIn(Language), StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true)))
            {
                choices.Add(new GroupChoice(group.Id, group.NameIn(Language), depth, PathOf(groups, group.Id)));
                Add(group.Id, depth + 1);
            }
        }
    }

    /// <summary>The target's name space and the English name: stable from then on, whatever the group is called later.</summary>
    private static SymbolGroupId NewId(SymbolArrangement at, string name)
    {
        var plain = string.Concat(name.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
        var space = SymbolGroupId.TryParse(at.Target + "/x", out _) ? at.Target : "user";
        var id = SymbolGroupId.TryParse(space + "/" + PartStarts.Slug(plain).Replace('+', '-').Trim('-', '.'), out var named) ? named : SymbolGroupId.Parse(space + "/group");
        var free = id;
        for (var i = 2; at.Groups.All.ContainsKey(free); i++)
        {
            free = SymbolGroupId.Parse(string.Create(CultureInfo.InvariantCulture, $"{id.Value}-{i}"));
        }

        return free;
    }

    private static string Language => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    internal static string NameOf(LibrarySymbol symbol) => symbol.DisplayName(Language);

    private string Overruled(string above, string target) => LibraryStrings.Format(LibraryStrings.ArrangeOverruled, SourceName(above), SourceName(target));

    private SymbolGroups Current() => _arrangement?.Groups ?? SymbolGroups.Of(_library.Catalog);

    private SymbolArrangement On(string target) => _arrangement is { } at && at.Target == target ? at : new SymbolArrangement(Layers(), target);

    /// <summary>While arranging only the library written to can be changed.</summary>
    private bool CanWrite(string source) => _arrangement is { } at ? at.Target == source : Targets.Any(t => t.Id == source);

    private List<SymbolGroupLayer> Layers() =>
        [.. _library.Sources.Where(s => s is { Enabled: true, Missing: false }).Select(s => _library.SymbolGroupsOf(s.Id) with { SourceLibrary = s.Id })];

    private IEnumerable<LibrarySymbol> OfType(FunctionTypeId type) => _library.Catalog.Symbols.Where(s => FunctionTypes.ForSymbol(s) == type);

    private string SourceName(string id) => _library.Sources.FirstOrDefault(s => s.Id == id)?.Name ?? id;

    private string NameOf(SymbolGroupId group) => Current().All.GetValueOrDefault(group)?.NameIn(Language) ?? group.Id;

    private string TypeName(LibrarySymbol symbol)
    {
        var type = FunctionTypes.ForSymbol(symbol);
        return FunctionTypes.Find(_library.Catalog, type)?.NameIn(Language) ?? type.ToString();
    }
}
