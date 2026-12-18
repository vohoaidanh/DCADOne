// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Library;
using Dcad.Modules.Library.Catalog;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Browser;

/// <summary>One row of the list (LB-05): what the columns show, computed from the entry once.</summary>
public sealed partial class EntryRowViewModel : ObservableObject
{
    private readonly Func<LibraryEntry, SymbolDef?> _preview;
    private SymbolDef? _thumbnail;
    private bool _thumbnailRead;

    [ObservableProperty]
    private bool _isFavourite;

    public EntryRowViewModel(LibraryEntry entry, LibraryIndex index, Func<LibraryEntry, SymbolDef?> preview)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(index);
        Entry = entry;
        _preview = preview;
        var source = index.Source(entry.SourceId);
        SourceName = source?.Name ?? entry.SourceId;
        Badge = source?.Badge ?? string.Empty;
        IsReadOnly = source?.IsReadOnly ?? true;
        Role = source?.Role ?? SourceRole.BuiltIn;
        var placer = entry.PlacedBy is { } by ? index.SourceName(by) : null;
        GroupSource = entry.Symbol is null ? SourceName : placer ?? LibraryStrings.PlacedByDcad;
        ShadowText = entry.HiddenBy is { } hides ? LibraryStrings.Format(LibraryStrings.RowHiddenBy, index.SourceName(hides)) : null;
        Difference = ShadowText
            ?? (entry.IsHiddenInInsert ? LibraryStrings.RowHiddenInInsert
            : entry.MovedFrom is { } from ? LibraryStrings.Format(LibraryStrings.RowMovedFrom, from)
            : placer is not null ? LibraryStrings.Format(LibraryStrings.RowPlacedBy, placer)
            : LibraryStrings.RowAsDcad);
        PlacedByBadge = entry.PlacedBy is { } placed ? index.Source(placed)?.Badge ?? "*" : string.Empty;
        PlacedByTip = entry.PlacedBy is not null ? LibraryStrings.Format(LibraryStrings.PlacedBy, index.SourceName(entry.PlacedBy)) : null;
        ShadowTip = entry.HiddenBy is { } above ? LibraryStrings.Format(LibraryStrings.HiddenBy, index.SourceName(above)) : null;
    }

    public LibraryEntry Entry { get; }

    public string Title => Entry.Title;

    public bool IsSymbol => Entry.Symbol is not null;

    public bool IsPart => !IsSymbol;

    /// <summary>CR-42: the row's second line - what a part is, the id of a symbol (its name says what it is).</summary>
    public string Subtitle => IsSymbol ? Entry.Id : Entry.Description;

    /// <summary>CR-42: under the group - the library that puts a symbol there, the library a part is in.</summary>
    public string GroupSource { get; }

    /// <summary>CR-42: how a symbol differs from what dcad's library says: moved, hidden in Insert, hidden by another copy, or not.</summary>
    public string Difference { get; }

    public bool IsDifferent => IsPlaced || IsHiddenInInsert || IsShadowed;

    /// <summary>The library whose copy is used instead of this one; null when this one is.</summary>
    public string? ShadowText { get; }

    public string PrefixOrValue => IsSymbol ? "-" + Entry.TagPrefix : Entry.Value;

    public string VariantOrRevision => IsSymbol ? Entry.Variant : Revision;

    /// <summary>The maker of a part, the function type of a symbol.</summary>
    public string Maker => Entry.Symbol is null ? Entry.Maker : Entry.FunctionName;

    public string Description => Entry.Description;

    public string CategoryName => Entry.CategoryName;

    /// <summary>The card's second line.</summary>
    public string MakerAndCategory => string.Join(" · ", new[] { Maker, CategoryName }.Where(t => t.Length > 0));

    public string Pins => Entry.Pins.ToString(CultureInfo.CurrentCulture);

    public string Value => Entry.Value;

    public string Revision => Entry.Revision.ToString(CultureInfo.CurrentCulture);

    public string SourceName { get; }

    public string Badge { get; }

    public bool HasBadge => Badge.Length > 0;

    public bool IsReadOnly { get; }

    /// <summary>CR-17: where the copy lives - the colour of its source pill.</summary>
    public SourceRole Role { get; }

    public bool IsProjectSource => Role == SourceRole.Project;

    public bool IsUserSource => Role == SourceRole.User;

    public bool IsBaseSource => Role is SourceRole.Bundled or SourceRole.BuiltIn;

    /// <summary>CR-17: the short word of the source pill.</summary>
    public string SourceShort => SourceShorts.Of(Role);

    /// <summary>CR-41: the mark of the user's library that says where the symbol is listed.</summary>
    public string PlacedByBadge { get; }

    public bool IsPlaced => PlacedByBadge.Length > 0;

    public string? PlacedByTip { get; }

    public bool IsHiddenInInsert => Entry.IsHiddenInInsert;

    public string PinsText => LibraryStrings.Format(LibraryStrings.PinsCount, Entry.Pins);

    public bool IsShadowed => Entry.IsShadowed;

    public string? ShadowTip { get; }

    public bool IsComplete => Entry.Status == EntryStatus.Complete;

    public bool IsPartial => Entry.Status == EntryStatus.Partial;

    public bool IsDraft => Entry.Status == EntryStatus.Draft;


    public string StatusText => StatusTexts.Of(Entry.Status);

    /// <summary>Drawn when the row first shows (the list is virtualized), then kept.</summary>
    public SymbolDef? Thumbnail
    {
        get
        {
            if (!_thumbnailRead)
            {
                _thumbnailRead = true;
                _thumbnail = _preview(Entry);
            }

            return _thumbnail;
        }
    }
}

internal static class StatusTexts
{
    public static string Of(EntryStatus status) => status switch
    {
        EntryStatus.Complete => LibraryStrings.StatusComplete,
        EntryStatus.Partial => LibraryStrings.StatusPartial,
        EntryStatus.Draft => LibraryStrings.StatusDraft,
        _ => LibraryStrings.StatusDraft,
    };
}

/// <summary>
/// The list (LB-05): the entries of the shown kind and node that match the search (and the ★ filter), sorted by a column.
/// Rows keep their view models across filters of one index, so a thumbnail is drawn once. Sets
/// <see cref="LibraryBrowserState.Selected"/>; the selected row stays while it is listed, else the first row is selected.
/// </summary>
public sealed partial class LibraryListViewModel : ObservableObject, IDisposable
{
    private readonly LibraryBrowserState _state;
    private readonly Func<LibraryEntry, SymbolDef?> _preview;
    private readonly Dictionary<string, EntryRowViewModel> _rows = new(StringComparer.Ordinal);
    private bool _updating;

    [ObservableProperty]
    private IReadOnlyList<EntryRowViewModel> _rowsShown = [];

    [ObservableProperty]
    private EntryRowViewModel? _selectedRow;

    [ObservableProperty]
    private string _sortColumn = "title";

    [ObservableProperty]
    private bool _sortDescending;

    public LibraryListViewModel(LibraryBrowserState state, Func<LibraryEntry, SymbolDef?> preview)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(preview);
        _state = state;
        _preview = preview;
        _state.PropertyChanged += OnStateChanged;
        _state.Favourites.Changed += OnFavouritesChanged;
        _state.Recent.Changed += OnRecentChanged;
        Refilter();
    }

    /// <summary>The recently used list is shared by the host's pages and editors and outlives this list.</summary>
    public void Dispose()
    {
        _state.PropertyChanged -= OnStateChanged;
        _state.Favourites.Changed -= OnFavouritesChanged;
        _state.Recent.Changed -= OnRecentChanged;
    }

    public string CountText => LibraryStrings.Format(_state.Kind == EntryKind.Part ? LibraryStrings.CountParts : LibraryStrings.CountSymbols, RowsShown.Count);

    public bool IsEmpty => RowsShown.Count == 0;

    public string TitleHeader => _state.Kind == EntryKind.Part ? LibraryStrings.ColumnMpn : LibraryStrings.ColumnSymbolName;

    public string MakerHeader => _state.Kind == EntryKind.Part ? LibraryStrings.ColumnMaker : LibraryStrings.ColumnFunctionType;

    public string PrefixHeader => _state.Kind == EntryKind.Part ? LibraryStrings.ColumnValue : LibraryStrings.ColumnPrefix;

    public string VariantHeader => _state.Kind == EntryKind.Part ? LibraryStrings.ColumnRevision : LibraryStrings.ColumnVariant;

    public string StatusHeader => _state.Kind == EntryKind.Part ? LibraryStrings.FieldStatus : LibraryStrings.ColumnDifference;

    /// <summary>CR-42: the bar over the list - what is listed, where, how many.</summary>
    public string HeaderText => LibraryStrings.Format(_state.Kind == EntryKind.Part ? LibraryStrings.ListPartsIn : LibraryStrings.ListSymbolsIn, ScopeText, RowsShown.Count);

    public string CategoryHeader => _state.Kind == EntryKind.Part ? LibraryStrings.ColumnCategory : LibraryStrings.ColumnGroup;

    /// <summary>The breadcrumb over the list: the node shown.</summary>
    public string ScopeText => (_state.Scope.SourceId is { } source ? _state.Index.SourceName(source) : LibraryStrings.AllLibraries)
        + (_state.Scope.Category is { } category ? "  ›  " + _state.Index.CategoryName(category) : string.Empty);

    [RelayCommand]
    private void Sort(string column)
    {
        SortDescending = column == SortColumn && !SortDescending;
        SortColumn = column;
        Refilter();
    }

    [RelayCommand]
    private void ToggleFavourite(EntryRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        _state.Favourites.Toggle(row.Entry.ItemKey);
    }

    partial void OnSelectedRowChanged(EntryRowViewModel? value)
    {
        if (!_updating)
        {
            _state.Selected = value?.Entry;
        }
    }

    private void OnFavouritesChanged(object? sender, EventArgs e)
    {
        foreach (var row in _rows.Values)
        {
            row.IsFavourite = _state.Favourites.Contains(row.Entry.ItemKey);
        }

        if (_state.FavouritesOnly)
        {
            Refilter();
        }
    }

    private void OnRecentChanged(object? sender, EventArgs e)
    {
        if (_state.RecentOnly)
        {
            Refilter();
        }
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(LibraryBrowserState.Index):
                _rows.Clear();
                Refilter();
                break;
            case nameof(LibraryBrowserState.Kind) or nameof(LibraryBrowserState.Scope) or nameof(LibraryBrowserState.SearchText)
                or nameof(LibraryBrowserState.FavouritesOnly) or nameof(LibraryBrowserState.RecentOnly):
                Refilter();
                break;
            case nameof(LibraryBrowserState.Selected) when _state.Selected?.Key != SelectedRow?.Entry.Key:
                _updating = true;
                SelectedRow = RowsShown.FirstOrDefault(r => r.Entry.Key == _state.Selected?.Key);
                _updating = false;
                break;
            default:
                break;
        }
    }

    private void Refilter()
    {
        var index = _state.Index;
        var query = LibraryQuery.Parse(_state.SearchText);
        var scope = _state.Scope;
        var shown = new List<EntryRowViewModel>();
        foreach (var entry in index.Of(_state.Kind))
        {
            if (scope.Includes(entry) && query.Matches(entry, index) && (!_state.FavouritesOnly || _state.Favourites.Contains(entry.ItemKey))
                && (!_state.RecentOnly || _state.Recent.Contains(entry.ItemKey)))
            {
                shown.Add(Row(entry, index));
            }
        }

        var sorted = Sorted(shown);
        var keep = _state.Selected?.Key;
        _updating = true;
        RowsShown = sorted;
        SelectedRow = sorted.FirstOrDefault(r => r.Entry.Key == keep) ?? (sorted.Count > 0 ? sorted[0] : null);
        _updating = false;
        _state.Selected = SelectedRow?.Entry;
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(TitleHeader));
        OnPropertyChanged(nameof(MakerHeader));
        OnPropertyChanged(nameof(CategoryHeader));
        OnPropertyChanged(nameof(PrefixHeader));
        OnPropertyChanged(nameof(VariantHeader));
        OnPropertyChanged(nameof(StatusHeader));
        OnPropertyChanged(nameof(HeaderText));
        OnPropertyChanged(nameof(ScopeText));
    }

    private EntryRowViewModel Row(LibraryEntry entry, LibraryIndex index)
    {
        if (!_rows.TryGetValue(entry.Key, out var row))
        {
            row = new EntryRowViewModel(entry, index, _preview) { IsFavourite = _state.Favourites.Contains(entry.ItemKey) };
            _rows[entry.Key] = row;
        }

        return row;
    }

    private List<EntryRowViewModel> Sorted(List<EntryRowViewModel> rows)
    {
        if (_state.RecentOnly)
        {
            return [.. rows.OrderBy(r => _state.Recent.RankOf(r.Entry.ItemKey))];
        }

        var text = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: true);
        var ordered = SortColumn switch
        {
            "maker" => Order(rows, r => r.Maker, text),
            "category" => Order(rows, r => r.CategoryName, text),
            "pins" => SortDescending ? rows.OrderByDescending(r => r.Entry.Pins) : rows.OrderBy(r => r.Entry.Pins),
            "prefix" => Order(rows, r => r.PrefixOrValue, text),
            "variant" when _state.Kind == EntryKind.Symbol => Order(rows, r => r.Entry.Variant, text),
            "variant" => SortDescending ? rows.OrderByDescending(r => r.Entry.Revision) : rows.OrderBy(r => r.Entry.Revision),
            "status" when _state.Kind == EntryKind.Symbol => Order(rows, r => r.Difference, text),
            "status" => SortDescending ? rows.OrderByDescending(r => r.Entry.Status) : rows.OrderBy(r => r.Entry.Status),
            _ => Order(rows, r => r.Title, text),
        };
        return [.. ordered.ThenBy(r => r.Entry.Id, StringComparer.Ordinal).ThenBy(r => r.Entry.SourceId, StringComparer.Ordinal)];
    }

    private IOrderedEnumerable<EntryRowViewModel> Order(List<EntryRowViewModel> rows, Func<EntryRowViewModel, string> key, StringComparer comparer) =>
        SortDescending ? rows.OrderByDescending(key, comparer) : rows.OrderBy(key, comparer);
}

/// <summary>CR-17: the source pill's word - Project, Library, Base.</summary>
public static class SourceShorts
{
    public static string Of(SourceRole role) => role switch
    {
        SourceRole.Project => LibraryStrings.SourceProjectShort,
        SourceRole.User => LibraryStrings.SourceLibraryShort,
        _ => LibraryStrings.SourceBaseShort,
    };
}
