// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Modules.Library.Catalog;

namespace Dcad.Modules.Library.Browser;

/// <summary>One node of the tree (D-67).</summary>
public sealed partial class TreeNodeViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isExpanded;

    /// <summary>CR-41: a symbol is dragged over the group and would land in it.</summary>
    [ObservableProperty]
    private bool _isDropTarget;

    /// <summary>CR-44: the name is a box in the tree.</summary>
    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private string _editText = string.Empty;

    public TreeNodeViewModel(TreeNodeData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Data = data;
        Children = [.. data.Children.Select(c => new TreeNodeViewModel(c))];
    }

    public TreeNodeData Data { get; }

    public ObservableCollection<TreeNodeViewModel> Children { get; }

    public string Label => Data.Label;

    public string Count => Data.Source?.IsMissing == true ? "—" : Data.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);

    public string Badge => Data.Source?.Badge ?? string.Empty;

    public bool HasBadge => Badge.Length > 0;

    /// <summary>CR-42: a library's second line - what it holds, and what it says about the symbol groups.</summary>
    public string Holds => string.Join(" · ", new[]
    {
        Data.Count > 0 || Data.Source is not { GroupChanges: > 0 } ? LibraryStrings.Format(LibraryStrings.LibraryHolds, Data.Groups, Data.Count) : string.Empty,
        Data.Source is { GroupChanges: > 0 } source ? LibraryStrings.Format(LibraryStrings.LibraryGroupChanges, source.GroupChanges) : string.Empty,
    }.Where(t => t.Length > 0));

    public bool HasGroupChanges => Data.Source is { GroupChanges: > 0 };

    /// <summary>CR-42: a library of the user's puts symbols in the group.</summary>
    public bool HasPlaced => Data.Placed > 0;

    public string PlacedText => LibraryStrings.Format(LibraryStrings.TreePlaced, Data.Placed);

    public bool IsOwn => Data.IsOwn;

    /// <summary>A row of the list of libraries.</summary>
    public bool IsSource => Data.Source is not null;

    /// <summary>CR-17: the project's own node - its badge in the project colour.</summary>
    public bool IsProject => Data.Source?.Role == Catalog.SourceRole.Project;

    public bool IsReadOnly => IsSource && Data.Source?.IsReadOnly == true;

    public bool IsWritable => IsSource && !IsReadOnly && !IsMissing;

    public bool IsMissing => Data.Source?.IsMissing == true;

    public bool IsAll => Data.Source is null && Data.Scope.Category is null;

    internal IEnumerable<TreeNodeViewModel> SelfAndDescendants() => Children.SelectMany(c => c.SelfAndDescendants()).Prepend(this);
}

/// <summary>The tree: rebuilt when the index or the kind changes, keeping what was open and the node shown; a node picked
/// sets <see cref="LibraryBrowserState.Scope"/>.</summary>
public sealed partial class LibraryTreeViewModel : ObservableObject
{
    private readonly LibraryBrowserState _state;
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private bool _rebuilding;
    private (TreeNodeViewModel Node, ObservableCollection<TreeNodeViewModel>? NewIn, Action<string> Done)? _editing;

    [ObservableProperty]
    private TreeNodeViewModel? _selectedLibrary;

    [ObservableProperty]
    private TreeNodeViewModel? _selectedNode;

    public LibraryTreeViewModel(LibraryBrowserState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        _state.PropertyChanged += OnStateChanged;
        Rebuild();
    }

    /// <summary>All libraries, the project, each library.</summary>
    public ObservableCollection<TreeNodeViewModel> Libraries { get; } = [];

    /// <summary>Everything, then the groups of the library chosen.</summary>
    public ObservableCollection<TreeNodeViewModel> Nodes { get; } = [];

    /// <summary>CR-44: the box of the node is shown and takes the keys.</summary>
    public event EventHandler<TreeNodeViewModel>? EditStarted;

    /// <summary>The group's name in a box; <paramref name="done"/> gets another name typed there. The group is found by its id: the tree may
    /// have been built again since a menu was opened on it.</summary>
    public void Edit(string category, Action<string> done)
    {
        EndEdit(keep: false);
        if (NodeOf(category) is { } node)
        {
            Start(node, null, done);
        }
    }

    /// <summary>A row that is only a box, inside a group or at the end of the tree; nothing is made until it has a name.</summary>
    public void AddRow(string? category, Action<string> done)
    {
        EndEdit(keep: false);
        var inside = category is null ? null : NodeOf(category);
        var rows = inside?.Children ?? Nodes;
        var row = new TreeNodeViewModel(new TreeNodeData(inside?.Data.Scope ?? _state.Scope, string.Empty, 0, null, []));
        rows.Add(row);
        inside?.IsExpanded = true;
        Start(row, rows, done);
    }

    /// <summary>The box closes: what was typed is taken, or left (also when it is empty or the old name).</summary>
    public void EndEdit(bool keep)
    {
        if (_editing is not { } editing)
        {
            return;
        }

        _editing = null; // first: closing the box takes the focus from it, which ends the edit too
        editing.Node.IsEditing = false;
        editing.NewIn?.Remove(editing.Node);
        var name = editing.Node.EditText.Trim();
        if (keep && name.Length > 0 && name != editing.Node.Label)
        {
            editing.Done(name);
        }
    }

    private TreeNodeViewModel? NodeOf(string category) => Nodes.SelectMany(n => n.SelfAndDescendants()).FirstOrDefault(n => n.Data.Scope.Category == category);

    private void Start(TreeNodeViewModel node, ObservableCollection<TreeNodeViewModel>? newIn, Action<string> done)
    {
        _editing = (node, newIn, done);
        node.EditText = node.Label;
        node.IsEditing = true;
        EditStarted?.Invoke(this, node);
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LibraryBrowserState.Index) or nameof(LibraryBrowserState.Kind) or nameof(LibraryBrowserState.IsArranging))
        {
            Rebuild();
        }
        else if (e.PropertyName == nameof(LibraryBrowserState.Scope))
        {
            if (Nodes.FirstOrDefault()?.Data.Scope.SourceId != _state.Scope.SourceId) // the groups listed are another library's
            {
                Rebuild();
            }
            else if (SelectedNode?.Data.Scope != _state.Scope)
            {
                Select(_state.Scope);
            }
        }
    }

    private void Rebuild()
    {
        EndEdit(keep: false);
        _rebuilding = true;
        foreach (var node in Nodes.SelectMany(n => n.SelfAndDescendants()))
        {
            if (node.IsExpanded)
            {
                _expanded.Add(node.Data.Scope.Category ?? string.Empty);
            }
            else
            {
                _expanded.Remove(node.Data.Scope.Category ?? string.Empty);
            }
        }

        Libraries.Clear();
        foreach (var data in LibraryTree.Libraries(_state.Index, _state.Kind))
        {
            Libraries.Add(new TreeNodeViewModel(data));
        }

        SelectedLibrary = Libraries.FirstOrDefault(l => l.Data.Scope.SourceId == _state.Scope.SourceId) ?? Libraries.FirstOrDefault();
        Nodes.Clear();
        foreach (var data in LibraryTree.Groups(_state.Index, _state.Kind, SelectedLibrary?.Data.Scope.SourceId, _state.IsArranging))
        {
            var node = new TreeNodeViewModel(data);
            foreach (var each in node.SelfAndDescendants())
            {
                each.IsExpanded = _expanded.Contains(each.Data.Scope.Category ?? string.Empty);
            }

            Nodes.Add(node);
        }

        _rebuilding = false;
        Select(_state.Scope);
    }

    private void Select(LibraryScope scope)
    {
        var all = Nodes.SelectMany(n => n.SelfAndDescendants()).ToList();
        var node = all.FirstOrDefault(n => n.Data.Scope == scope) ?? Nodes.FirstOrDefault();
        _rebuilding = true;
        SelectedNode = node;
        foreach (var over in all.Where(n => n != node && n.SelfAndDescendants().Contains(node)))
        {
            over.IsExpanded = true; // a group made or chosen elsewhere is in sight
        }

        _rebuilding = false;
        if (node is not null && node.Data.Scope != scope)
        {
            _state.Scope = node.Data.Scope; // the node shown is gone: back to everything
        }
    }

    /// <summary>Another library: the same group of it, or everything when it has none there.</summary>
    partial void OnSelectedLibraryChanged(TreeNodeViewModel? value)
    {
        if (!_rebuilding && value is not null)
        {
            _state.Scope = _state.Scope with { SourceId = value.Data.Scope.SourceId };
        }
    }

    partial void OnSelectedNodeChanged(TreeNodeViewModel? value)
    {
        if (!_rebuilding && value is not null)
        {
            _state.Scope = value.Data.Scope;
        }
    }
}
