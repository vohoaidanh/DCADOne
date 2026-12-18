// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.Input;
using Dcad.Core;

namespace Dcad.Modules.Library.Browser.Arranging;

/// <summary>One line of the group tree's menu; with no command and no lines inside it only says something.</summary>
public sealed record GroupMenuItem(string Id, string Label, IRelayCommand? Command = null, string? Gesture = null, IReadOnlyList<GroupMenuItem>? Items = null)
{
    public static GroupMenuItem Separator { get; } = new("-", "-");
}

/// <summary>CR-44: the right-click menu of a symbol group on the left - made, renamed (in the tree itself), moved, taken away, and the
/// selected symbol moved into it.</summary>
public sealed class GroupMenu(SymbolArrangingViewModel arranging, LibraryTreeViewModel tree, LibraryBrowserState state)
{
    /// <summary>The menu of a node; null or a node that is no group of the libraries: only a new group at the top.</summary>
    public IReadOnlyList<GroupMenuItem> Of(TreeNodeViewModel? node)
    {
        if (state.Kind != Catalog.EntryKind.Symbol)
        {
            return []; // product groups have a page of their own
        }

        if (arranging.Targets.Count == 0)
        {
            return [new("none", LibraryStrings.ArrangeNoLibrary)];
        }

        if (GroupOf(node) is not { } group)
        {
            return [Item("new", LibraryStrings.NewGroup, () => tree.AddRow(null, name => arranging.MakeGroup(name, null)))];
        }

        var items = new List<GroupMenuItem>
        {
            Item("new", LibraryStrings.MenuNewGroupInside, () => tree.AddRow(group.Value, name => arranging.MakeGroup(name, group))),
            Item("rename", LibraryStrings.MenuRenameGroup, () => Rename(group), "F2"),
            new("move", LibraryStrings.MenuMoveGroup, Items:
            [
                .. arranging.ParentsFor(group).Select(p => Item("move:" + p.Id?.Value, p.Path, () => arranging.MoveGroup(group, p.Id), can: p.Id != arranging.ParentOf(group))),
            ]),
        };
        if (state.Selected is { Symbol: { } symbol })
        {
            items.Add(GroupMenuItem.Separator);
            items.Add(Item("here", LibraryStrings.Format(LibraryStrings.MenuMoveSymbolHere, SymbolArrangingViewModel.NameOf(symbol)), () => arranging.Move(symbol, group),
                can: arranging.GroupOf(symbol) != group));
        }

        if (arranging.RemoveTextOf(group) is { } remove)
        {
            items.Add(GroupMenuItem.Separator);
            items.Add(Item("remove", remove, () => arranging.AskRemove(group)));
        }

        return items;
    }

    /// <summary>The group's name becomes a box in the tree; false when the node cannot be renamed.</summary>
    public bool Rename(TreeNodeViewModel? node)
    {
        if (state.Kind != Catalog.EntryKind.Symbol || arranging.Targets.Count == 0 || GroupOf(node) is not { } group)
        {
            return false;
        }

        Rename(group);
        return true;
    }

    private void Rename(SymbolGroupId group) => tree.Edit(group.Value, name => arranging.RenameGroup(group, name));

    private static SymbolGroupId? GroupOf(TreeNodeViewModel? node) =>
        SymbolGroupId.TryParse(node?.Data.Scope.Category, out var group) && group != Core.Library.SymbolGroups.Other ? group : null;

    private static GroupMenuItem Item(string id, string label, Action run, string? gesture = null, bool can = true) =>
        new(id, label, new RelayCommand(run, () => can), gesture);
}
