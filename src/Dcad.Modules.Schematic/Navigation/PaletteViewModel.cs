// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>One thing of the palette: its picture, its name, what it carries when it is dragged onto a page.</summary>
public sealed partial class PaletteItem(CatalogRow row) : ObservableObject
{
    /// <summary>It is in hand: the next click on the page places it.</summary>
    [ObservableProperty]
    private bool _isInHand;

    public CatalogRow Row { get; } = row;

    public string Title => Row.Title;

    public string Subtitle => Row.Subtitle;

    public SymbolDef? Picture => Row.Thumbnail;

    public string Tip => SchematicStrings.Format(SchematicStrings.PaletteItemTip, Row.Key is PartId && Row.Subtitle.Length > 0 ? $"{Row.Title} - {Row.Subtitle}" : Row.Title);

    /// <summary>It stands in Most used because the user put it there.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CommonText))]
    private bool _isFavourite;

    /// <summary>One of the symbols nearly every circuit has: always in Most used.</summary>
    public bool IsAlwaysCommon { get; init; }

    public string CommonText => IsFavourite ? SchematicStrings.PaletteCommonRemove : SchematicStrings.PaletteCommonAdd;

    public string? DragText => Row.Key switch
    {
        SymbolRef symbol => PlacementText.Of(symbol),
        PartId part => PlacementText.Of(part),
        _ => null,
    };
}

/// <summary>A group of the palette, folded or not; the fold is remembered.</summary>
public sealed partial class PaletteGroup(string id, string title, IReadOnlyList<PaletteItem> items, bool isExpanded, Action changed) : ObservableObject
{
    [ObservableProperty]
    private bool _isExpanded = isExpanded;

    public string Id { get; } = id;

    public string Title { get; } = title;

    public IReadOnlyList<PaletteItem> Items { get; } = items;

    partial void OnIsExpandedChanged(bool value) => changed();
}

/// <summary>
/// The palette beside the page (CR-55): every symbol by its group (CR-40), one click takes it in hand, a drag drops it; a search finds
/// symbols and real parts together. No dialog stands between the eye and the page; the whole catalogue with its table stays on P.
/// </summary>
public sealed partial class PaletteViewModel : ObservableObject
{
    /// <summary>The groups folded by hand or from the start, in the module's settings.</summary>
    public const string FoldedKey = "palette.folded";

    /// <summary>Folded at first: what a power circuit rarely takes one by one.</summary>
    private const string FoldedAtFirst = "dcad/io;dcad/network;dcad/discrete;dcad/connection";

    /// <summary>The first group: what nearly every circuit has, then what the user added (the stars of the Library page).</summary>
    private const string CommonId = "common";

    private static readonly string[] Common =
    [
        "battery", "ground-chassis", "fuse", "switch-toggle", "push-button", "relay-coil", "contact-no", "contact-changeover",
        "lamp", "motor", "solenoid", "sensor-3wire",
    ];

    /// <summary>The most real parts a search lists.</summary>
    private const int MostParts = 40;

    private readonly IUiHost _host;
    private readonly SchematicPages _pages;
    private readonly Favourites _favourites;
    private IReadOnlyList<CatalogRow> _symbols = [];
    private IReadOnlyList<CatalogRow>? _parts; // read at the first search
    private Dictionary<string, PaletteItem> _items = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearching), nameof(ShowsGroups))]
    private string _searchText = string.Empty;

    public PaletteViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _pages = SchematicPages.For(host);
        _favourites = Favourites.For(host.Settings);
        _favourites.Changed += (_, _) => Fill();
        host.StoreChanged += (_, _) => Fill();
        host.Library.Changed += (_, _) => Fill();
        _pages.InHandChanged += (_, _) => ShowInHand();
        _pages.PaletteFocusRequested += (_, _) => FocusRequested?.Invoke(this, EventArgs.Empty);
        Fill();
    }

    /// <summary>The search box takes the focus (I).</summary>
    public event EventHandler? FocusRequested;

    public ObservableCollection<PaletteGroup> Groups { get; } = [];

    /// <summary>The symbols a search found.</summary>
    public ObservableCollection<PaletteItem> Found { get; } = [];

    /// <summary>The real parts a search found.</summary>
    public ObservableCollection<PaletteItem> FoundParts { get; } = [];

    public bool HasProject => _host.Store is not null;

    public bool IsSearching => HasProject && CatalogSearch.Terms(SearchText).Length > 0;

    public bool ShowsGroups => HasProject && !IsSearching;

    public bool HasFoundParts => IsSearching && FoundParts.Count > 0;

    public bool FoundNothing => IsSearching && Found.Count + FoundParts.Count == 0;

    /// <summary>Takes it in hand, on the page shown last.</summary>
    [RelayCommand]
    private void Take(PaletteItem? item)
    {
        switch (item?.Row.Key)
        {
            case SymbolRef symbol:
                _host.RunCommand($"PLACESYM {symbol}");
                break;
            case PartId part:
                _host.RunCommand($"PLACEPART {part}");
                break;
        }
    }

    /// <summary>Right click on a real part: its page, to change it.</summary>
    [RelayCommand]
    private void Edit(PaletteItem? item)
    {
        if (item?.Row.Key is PartId part)
        {
            _host.RunCommand($"EDITCOMPONENT {part}");
        }
    }

    /// <summary>Right click: into Most used, or out of it.</summary>
    [RelayCommand]
    private void ToggleCommon(PaletteItem? item)
    {
        if (item is not null)
        {
            _favourites.Toggle(item.Row.ItemKey);
        }
    }

    /// <summary>Enter in the search box: the first one found.</summary>
    [RelayCommand]
    private void TakeFirst() => Take(Found.FirstOrDefault() ?? FoundParts.FirstOrDefault());

    [RelayCommand]
    private void New() => _host.RunCommand("NEWPART");

    [RelayCommand]
    private void ShowAll() => _host.RunCommand("PLACEPART");

    public void ReportProblem(string message) => _host.Report(message, MessageSeverity.Warning);

    partial void OnSearchTextChanged(string value) => Find();

    private void Fill()
    {
        _parts = null;
        _symbols = _host.Store is { } store ? CatalogRows.Symbols(store.Current, store.Context.Parts, _host.Library) : [];
        _items = [];
        var folded = (_host.Settings.Read(FoldedKey) ?? FoldedAtFirst).Split(';').ToHashSet(StringComparer.Ordinal);
        Groups.Clear();
        var common = CommonItems();
        if (common.Count > 0)
        {
            Groups.Add(new PaletteGroup(CommonId, SchematicStrings.PaletteCommon, common, !folded.Contains(CommonId), KeepFolds));
        }

        foreach (var group in _symbols.GroupBy(r => r.Path[0].Value).OrderBy(g => g.First().Path[0].Order).ThenBy(g => g.First().Path[0].Label, StringComparer.CurrentCulture))
        {
            // Inside a group: its own order (coils before contacts), then as the catalogue lists them.
            var items = group.OrderBy(r => r.Path.Count > 1 ? r.Path[1].Order : 0).Select(ItemOf).ToList();
            Groups.Add(new PaletteGroup(group.Key, group.First().Path[0].Label, items, !folded.Contains(group.Key), KeepFolds));
        }

        OnPropertyChanged(nameof(HasProject));
        OnPropertyChanged(nameof(ShowsGroups));
        Find();
        ShowInHand();
    }

    private List<PaletteItem> CommonItems()
    {
        if (_host.Store is not { } store)
        {
            return [];
        }

        var byKey = _symbols.ToDictionary(r => r.ItemKey, StringComparer.Ordinal);
        var items = Common.Select(n => CatalogItemKey.Of(SymbolRef.Parse("dcad.iec/" + n))).Where(byKey.ContainsKey).Select(k => ItemOf(byKey[k])).ToList();
        items.AddRange(_symbols.Where(r => _favourites.Contains(r.ItemKey)).Select(ItemOf).Where(i => !items.Contains(i)));
        if (store.Context.Parts.Parts.Any(p => _favourites.Contains(CatalogItemKey.Of(p.Id))))
        {
            _parts ??= CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library);
            items.AddRange(_parts.Where(r => _favourites.Contains(r.ItemKey)).Select(ItemOf));
        }

        return items;
    }

    private void Find()
    {
        Found.Clear();
        FoundParts.Clear();
        if (IsSearching && _host.Store is { } store)
        {
            _parts ??= CatalogRows.Parts(store.Current, store.Context.Parts, _host.Library);
            foreach (var row in CatalogSearch.Find(_symbols, SearchText))
            {
                Found.Add(ItemOf(row));
            }

            foreach (var row in CatalogSearch.Find(_parts, SearchText).Take(MostParts))
            {
                FoundParts.Add(ItemOf(row));
            }
        }

        OnPropertyChanged(nameof(IsSearching));
        OnPropertyChanged(nameof(ShowsGroups));
        OnPropertyChanged(nameof(HasFoundParts));
        OnPropertyChanged(nameof(FoundNothing));
    }

    /// <summary>One item per symbol or part, wherever it shows: marked in hand in both.</summary>
    private PaletteItem ItemOf(CatalogRow row) =>
        _items.TryGetValue(row.ItemKey, out var item) ? item : _items[row.ItemKey] = new PaletteItem(row)
        {
            IsInHand = row.ItemKey == _pages.InHand,
            IsFavourite = _favourites.Contains(row.ItemKey),
            IsAlwaysCommon = row.Key is SymbolRef { Value: var id } && Common.Any(n => id == "dcad.iec/" + n),
        };

    private void ShowInHand()
    {
        foreach (var (key, item) in _items)
        {
            item.IsInHand = key == _pages.InHand;
        }
    }

    private void KeepFolds() => _host.Settings.Write(FoldedKey, string.Join(';', Groups.Where(g => !g.IsExpanded).Select(g => g.Id)));
}
