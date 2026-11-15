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

    public string Badge => Data.Scope.Category is null ? Data.Source?.Badge ?? string.Empty : string.Empty;

    public bool HasBadge => Badge.Length > 0;

    public bool IsSource => Data.Scope.Category is null;

    /// <summary>CR-17: the project's own node - its badge in the project colour.</summary>
    public bool IsProject => Data.Source?.Role == Catalog.SourceRole.Project;

    public bool IsReadOnly => IsSource && Data.Source?.IsReadOnly == true;

    public bool IsMissing => Data.Source?.IsMissing == true;

    public bool IsAll => Data.Source is null && Data.Scope.Category is null;

    /// <summary>A glyph for the node: all, project, bundled or built-in, a folder; none for a category.</summary>
    public string Icon => !IsSource ? string.Empty
        : IsAll ? "▦"
        : Data.Source!.Role switch
        {
            SourceRole.Project => "★",
            SourceRole.Bundled or SourceRole.BuiltIn => "▣",
            _ => "▤",
        };

    internal IEnumerable<TreeNodeViewModel> SelfAndDescendants() => Children.SelectMany(c => c.SelfAndDescendants()).Prepend(this);
}

/// <summary>The tree: rebuilt when the index or the kind changes, keeping what was open and the node shown; a node picked
/// sets <see cref="LibraryBrowserState.Scope"/>.</summary>
public sealed partial class LibraryTreeViewModel : ObservableObject
{
    private readonly LibraryBrowserState _state;
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal) { LibraryScope.All.Key, LibraryIndex.ProjectId + "|" };
    private bool _rebuilding;

    [ObservableProperty]
    private TreeNodeViewModel? _selectedNode;

    public LibraryTreeViewModel(LibraryBrowserState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        _state.PropertyChanged += OnStateChanged;
        Rebuild();
    }

    public ObservableCollection<TreeNodeViewModel> Nodes { get; } = [];

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LibraryBrowserState.Index) or nameof(LibraryBrowserState.Kind))
        {
            Rebuild();
        }
        else if (e.PropertyName == nameof(LibraryBrowserState.Scope) && SelectedNode?.Data.Scope != _state.Scope)
        {
            Select(_state.Scope);
        }
    }

    private void Rebuild()
    {
        _rebuilding = true;
        foreach (var node in Nodes.SelectMany(n => n.SelfAndDescendants()))
        {
            if (node.IsExpanded)
            {
                _expanded.Add(node.Data.Scope.Key);
            }
            else
            {
                _expanded.Remove(node.Data.Scope.Key);
            }
        }

        Nodes.Clear();
        foreach (var data in LibraryTree.Build(_state.Index, _state.Kind))
        {
            var node = new TreeNodeViewModel(data);
            foreach (var each in node.SelfAndDescendants())
            {
                each.IsExpanded = _expanded.Contains(each.Data.Scope.Key);
            }

            Nodes.Add(node);
        }

        _rebuilding = false;
        Select(_state.Scope);
    }

    private void Select(LibraryScope scope)
    {
        var node = Nodes.SelectMany(n => n.SelfAndDescendants()).FirstOrDefault(n => n.Data.Scope == scope) ?? Nodes.FirstOrDefault();
        _rebuilding = true;
        SelectedNode = node;
        _rebuilding = false;
        if (node is not null && node.Data.Scope != scope)
        {
            _state.Scope = node.Data.Scope; // the node shown is gone: back to All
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
