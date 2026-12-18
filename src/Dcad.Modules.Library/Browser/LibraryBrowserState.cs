// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Browser;

/// <summary>
/// D-70: the one object the Library Manager's regions share - what is indexed, which kind and node is shown, the search,
/// the favourites filter, the selected row. The tree, the list and the details read and set it and never reference each
/// other, so a region can be moved, replaced or left out without touching the others.
/// </summary>
public sealed partial class LibraryBrowserState(Favourites favourites, RecentlyUsed recent) : ObservableObject
{
    [ObservableProperty]
    private LibraryIndex _index = LibraryIndex.Empty;

    [ObservableProperty]
    private EntryKind _kind = EntryKind.Part;

    [ObservableProperty]
    private LibraryScope _scope = LibraryScope.All;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _favouritesOnly;

    /// <summary>D-100: only what was placed lately, newest first.</summary>
    [ObservableProperty]
    private bool _recentOnly;

    /// <summary>CR-41: the symbol groups are being arranged - the tree shows the empty ones too.</summary>
    [ObservableProperty]
    private bool _isArranging;

    [ObservableProperty]
    private LibraryEntry? _selected;

    public Favourites Favourites { get; } = favourites;

    public RecentlyUsed Recent { get; } = recent;
}
