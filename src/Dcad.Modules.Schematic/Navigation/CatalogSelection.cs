// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>One drawing in the preview of a row: a symbol, or a piece of a part, with its caption.</summary>
public sealed record CatalogPreview(SymbolDef? Symbol, string Caption);

/// <summary>One line of a row's details (<c>Maker · Bosch</c>).</summary>
public sealed record CatalogFact(string Label, string Value);

/// <summary>
/// One row of a selection dialog (DL-09, DL-10): what it is (<see cref="Key"/>: a <see cref="Dcad.Core.SymbolRef"/> or a
/// <see cref="Dcad.Core.PartId"/>), how it reads, how a search finds it, and its preview and details, built when first
/// shown.
/// </summary>
public sealed partial class CatalogRow(
    object key,
    string title,
    string subtitle,
    string category,
    Func<string, bool> matches,
    Func<IReadOnlyList<CatalogPreview>> previews,
    Func<IReadOnlyList<CatalogFact>> facts) : ObservableObject
{
    /// <summary>The star: the same mark as on the Library page.</summary>
    [ObservableProperty]
    private bool _isFavourite;

    private readonly Lazy<IReadOnlyList<CatalogPreview>> _previews = new(previews);
    private readonly Lazy<IReadOnlyList<CatalogFact>> _facts = new(facts);

    public object Key { get; } = key;

    /// <summary>How the lists of used and favourite items name the row.</summary>
    public string ItemKey { get; } = key switch
    {
        PartId part => CatalogItemKey.Of(part),
        SymbolRef symbol => CatalogItemKey.Of(symbol),
        _ => throw new ArgumentException("A row is a part or a symbol.", nameof(key)),
    };

    /// <summary>The row is a part to buy, not a symbol.</summary>
    public bool IsRealPart => Key is PartId;

    /// <summary>The open project has it.</summary>
    public bool InProject { get; init; }

    public string Title { get; } = title;

    public string Subtitle { get; } = subtitle;

    /// <summary>What the left list groups the row under: a part's product group id, a symbol's group (CR-40).</summary>
    public string Category { get; } = category;

    /// <summary>The name of <see cref="Category"/> in the UI language.</summary>
    public string CategoryName { get; init; } = string.Empty;

    /// <summary>CR-39: where the row stands in the tree, the widest step first; the category alone when the source gives none.</summary>
    public IReadOnlyList<CatalogLevel> Path
    {
        get => field ??= [new CatalogLevel(Category, CategoryName)];
        init;
    }

    /// <summary>The table's headings for rows of this kind.</summary>
    public required CatalogColumns Columns { get; init; }

    /// <summary>The cells under <see cref="Columns"/>.</summary>
    public required CatalogColumns Cells { get; init; }

    public int PinCount { get; init; }

    /// <summary>The name of the library, or the project, the row comes from (the filter's Source).</summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>The drawing standard of a symbol; empty when it follows none, and for a part.</summary>
    public string Standard { get; init; } = string.Empty;

    /// <summary>LB-10: where the row comes from (<c>P</c> the project, a user library's first letter); empty for the
    /// bundled library and the built-in parts.</summary>
    public string Badge { get; init; } = string.Empty;

    public string? BadgeTip { get; init; }

    public bool HasBadge => Badge.Length > 0;

    public IReadOnlyList<CatalogPreview> Previews => _previews.Value;

    /// <summary>The row's small picture: its first preview.</summary>
    public SymbolDef? Thumbnail => Previews.Count > 0 ? Previews[0].Symbol : null;

    public IReadOnlyList<CatalogFact> Facts => _facts.Value;

    public bool Matches(string term) => matches(term);
}

/// <summary>What a selection dialog remembers between two openings (DL-07): the search, the category, the last pick.</summary>
public sealed class CatalogMemory
{
    public string Search { get; set; } = string.Empty;

    public string? Category { get; set; }

    public object? Last { get; set; }
}

/// <summary>
/// CR-37 a: one tab of the Insert dialog - Part or Symbol: its own title, search hint, footer line, rows (read when the tab is
/// shown, and again when the libraries change) and memory.
/// </summary>
public sealed record CatalogTab(string Key, string Label, string Title, string SearchHint, string Note, Func<IReadOnlyList<CatalogRow>> Rows, CatalogMemory Memory)
{
    /// <summary>One line on when to use this tab (CR-37 c).</summary>
    public string Purpose { get; init; } = string.Empty;

    /// <summary>The tab of parts, not of symbols (its picture).</summary>
    public bool IsParts { get; init; }

    public override string ToString() => Label;
}

/// <summary>
/// The Symbol selection and Part selection dialogs (DL-09, DL-10, CR-10): categories on the left, the rows matching the
/// search (every term must match) in the middle, the selected row's preview and details on the right. <see cref="Accept"/>
/// sets <see cref="Chosen"/> and raises <see cref="Accepted"/>; the caller does the placing.
/// </summary>
public sealed partial class CatalogSelectionViewModel : ObservableObject
{
    private IReadOnlyList<CatalogRow> _all;
    private CatalogMemory _memory;
    private bool _switching;
    private readonly RecentlyUsed _recent;
    private readonly Favourites _favourites;

    /// <summary>Each tab left while the dialog is open, as it was left; its memory is written only by <see cref="Accept"/>.</summary>
    private readonly Dictionary<string, CatalogMemory> _leftTabs = [];

    /// <summary>CR-37 a: the tab shown, when the dialog has tabs (Insert: Part, Symbol); null for a one-list dialog.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Purpose), nameof(HasPurpose))]
    private CatalogTab? _selectedTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    private string _title;

    [ObservableProperty]
    private string _searchHint;

    [ObservableProperty]
    private string _note;

    [ObservableProperty]
    private string _searchText;

    [ObservableProperty]
    private CatalogCategory? _selectedCategory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(HasManyPreviews))]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private CatalogRow? _selectedRow;

    /// <summary>The narrowing filter is on (when the caller gave one).</summary>
    [ObservableProperty]
    private bool _narrowOn = true;

    /// <summary>CR-39, the filter: rows of one source only; the first choice (or null) is every source.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFiltered))]
    [NotifyCanExecuteChangedFor(nameof(ClearFilterCommand))]
    private string? _selectedSource;

    /// <summary>CR-40, the filter: symbols of one drawing standard only; the first choice (or null) is every one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFiltered))]
    [NotifyCanExecuteChangedFor(nameof(ClearFilterCommand))]
    private string? _selectedStandard;

    /// <summary>CR-39, the filter: rows with so many pins only.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFiltered))]
    [NotifyCanExecuteChangedFor(nameof(ClearFilterCommand))]
    private CatalogPinRange? _selectedPins;

    /// <summary>CR-39: the turn the preview shows and the symbol is taken in hand with, by <see cref="Dcad.Core.Rotation"/>'s value.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rotation))]
    private int _rotationIndex;

    private Func<CatalogRow, bool>? _narrow;

    public CatalogSelectionViewModel(string title, string searchHint, string note, IEnumerable<CatalogRow> rows, IModuleSettings settings, CatalogMemory? memory = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _title = title;
        _searchHint = searchHint;
        _note = note;
        _all = [.. rows];
        _recent = RecentlyUsed.For(settings);
        _favourites = Favourites.For(settings);
        _memory = memory ?? new CatalogMemory();
        _searchText = _memory.Search;
        FillCategories();
        FillSources();
        _selectedSource = Sources[0];
        _selectedStandard = Standards[0];
        _selectedPins = PinRanges[0];
        _selectedCategory = Node(_memory.Category);
        Uncover(_selectedCategory);
        ApplyFilter(_memory.Last);
    }

    /// <summary>CR-37 a: the Insert dialog - the tabs, opened on <paramref name="start"/> (its key); P and Y open it on theirs.</summary>
    public CatalogSelectionViewModel(IReadOnlyList<CatalogTab> tabs, string start, IModuleSettings settings)
        : this(First(tabs, start).Title, First(tabs, start).SearchHint, First(tabs, start).Note, First(tabs, start).Rows(), settings, First(tabs, start).Memory)
    {
        Tabs = tabs;
        _selectedTab = First(tabs, start);
        CanTurn = true;
    }

    /// <summary>The dialog's tabs; empty for a one-list dialog.</summary>
    public IReadOnlyList<CatalogTab> Tabs { get; } = [];

    public bool HasTabs => Tabs.Count > 1;

    /// <summary>When to use the tab shown (CR-37 c); empty for a one-list dialog.</summary>
    public string Purpose => SelectedTab?.Purpose ?? string.Empty;

    public bool HasPurpose => Purpose.Length > 0;

    /// <summary>
    /// An optional filter the caller adds with its own check box (LB-11: Change part offers parts the device fits,
    /// SF-07, MD-07); off shows every row. Null = no check box.
    /// </summary>
    public Func<CatalogRow, bool>? Narrow
    {
        get => _narrow;
        set
        {
            _narrow = value;
            OnPropertyChanged(nameof(HasNarrow));
            ApplyFilter(SelectedRow?.Key);
        }
    }

    public string? NarrowLabel { get; init; }

    /// <summary>The accept button's text: Place for the ribbon's Part and Symbol, Choose where a part goes back to a dialog.</summary>
    public string AcceptLabel { get; init; } = SchematicStrings.SymbolsPlace;

    public bool HasNarrow => _narrow is not null;

    /// <summary>Every node of the tree, from All down, as it lists them.</summary>
    public IReadOnlyList<CatalogCategory> Categories { get; private set; } = [];

    /// <summary>CR-40 d: the lists above the tree - Recent, Favourites, In this project.</summary>
    public IReadOnlyList<CatalogCategory> Lists { get; private set; } = [];

    /// <summary>CR-39: what stands on the left - the lists, then the groups under their one root, All.</summary>
    public ObservableCollection<CatalogCategory> Tree { get; } = [];

    /// <summary>The table's headings: the rows' own.</summary>
    public CatalogColumns? Columns => _all.Count > 0 ? _all[0].Columns : null;

    /// <summary>The filter's sources: all, then each the rows come from.</summary>
    public ObservableCollection<string> Sources { get; } = [];

    /// <summary>The filter's drawing standards: all, then each the rows follow.</summary>
    public ObservableCollection<string> Standards { get; } = [];

    /// <summary>Parts follow no drawing standard: their tab has no such filter.</summary>
    public bool HasStandards => Standards.Count > 1;

    public IReadOnlyList<CatalogPinRange> PinRanges { get; } =
    [
        new(SchematicStrings.FilterAnyPins, 0, int.MaxValue),
        new("1", 1, 1),
        new("2", 2, 2),
        new("3", 3, 3),
        new("4 – 9", 4, 9),
        new("≥ 10", 10, int.MaxValue),
    ];

    /// <summary>The filter hides rows (its button says so).</summary>
    public bool IsFiltered => SourceFilter is not null || StandardFilter is not null || PinFilter is not null;

    private string? SourceFilter => SelectedSource is { } source && Sources.IndexOf(source) > 0 ? source : null;

    private string? StandardFilter => SelectedStandard is { } standard && Standards.IndexOf(standard) > 0 ? standard : null;

    private CatalogPinRange? PinFilter => ReferenceEquals(SelectedPins, PinRanges[0]) ? null : SelectedPins;

    /// <summary>The Insert dialog: what is chosen goes in hand, so it can be turned here first. Choosing a part for a device cannot.</summary>
    public bool CanTurn { get; }

    public IReadOnlyList<string> Rotations { get; } = [SchematicStrings.RotationDefault, "90°", "180°", "270°"];

    public Rotation Rotation => (Rotation)Math.Clamp(RotationIndex, 0, 3);

    /// <summary>The project the dialog inserts into, for the window's title.</summary>
    public string ProjectName { get; init; } = string.Empty;

    public string WindowTitle => ProjectName.Length == 0 ? Title : SchematicStrings.Format(SchematicStrings.SelectionWindowTitle, Title, ProjectName);

    public ObservableCollection<CatalogRow> Rows { get; } = [];

    public bool IsEmpty => Rows.Count == 0;

    /// <summary>Why no row shows: a list with nothing in it says how it fills.</summary>
    public string EmptyText => string.IsNullOrWhiteSpace(SearchText) && SelectedCategory is { Count: 0 } node
        ? node.List switch
        {
            CatalogList.Recent => SchematicStrings.ListRecentEmpty,
            CatalogList.Favourites => SchematicStrings.ListFavouritesEmpty,
            CatalogList.Project => SchematicStrings.ListProjectEmpty,
            _ => SchematicStrings.SelectionEmpty,
        }
        : SchematicStrings.SelectionEmpty;

    public bool HasSelection => SelectedRow is not null;

    /// <summary>A part drawn in pieces: each preview is named.</summary>
    public bool HasManyPreviews => SelectedRow?.Previews.Count > 1;

    /// <summary>The key of the accepted row; null while open or when cancelled.</summary>
    public object? Chosen { get; private set; }

    public event EventHandler? Accepted;

    /// <summary>Up / Down from the search box (DL-09): the selection moves without leaving the box.</summary>
    public void MoveSelection(int step)
    {
        if (Rows.Count == 0)
        {
            return;
        }

        var index = SelectedRow is { } row ? Rows.IndexOf(row) : -1;
        SelectedRow = Rows[Math.Clamp(index + step, 0, Rows.Count - 1)];
    }

    /// <summary>
    /// LB-12: the libraries changed while the dialog is open - the rows are read again; the search, the category (when it
    /// still has rows, else All) and the selected row (when it still shows) stay.
    /// </summary>
    public void Replace(IEnumerable<CatalogRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var keep = SelectedRow?.Key;
        var category = SelectedCategory?.Value;
        var (source, standard) = (SourceFilter, StandardFilter);
        var open = Categories.Where(c => c.IsExpanded).Select(c => c.Value).ToHashSet();
        _switching = true;
        try
        {
            _all = [.. rows];
            FillCategories();
            foreach (var node in Categories)
            {
                node.IsExpanded = open.Contains(node.Value);
            }

            FillSources();
            SelectedCategory = Node(category);
            SelectedSource = source is not null && Sources.Contains(source) ? source : Sources[0];
            SelectedStandard = standard is not null && Standards.Contains(standard) ? standard : Standards[0];
        }
        finally
        {
            _switching = false;
        }

        ApplyFilter(keep);
    }

    private void FillCategories()
    {
        var root = CatalogCategory.Tree(_all, SchematicStrings.PartCategoryAll, StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: false));
        Categories = [.. root.WithAll()];
        foreach (var row in _all)
        {
            row.IsFavourite = _favourites.Contains(row.ItemKey);
        }

        Lists =
        [
            NewList(CatalogList.Recent, SchematicStrings.ListRecent),
            NewList(CatalogList.Favourites, SchematicStrings.ListFavourites),
            NewList(CatalogList.Project, SchematicStrings.ListProject),
        ];
        Tree.Clear();
        foreach (var list in Lists)
        {
            Tree.Add(list);
        }

        Tree.Add(root);
        OnPropertyChanged(nameof(Columns));
    }

    private CatalogCategory NewList(CatalogList list, string label) =>
        new($"list:{list}", label, [.. _all.Where(r => InList(r, list))], []) { List = list };

    private bool InList(CatalogRow row, CatalogList list) => list switch
    {
        CatalogList.Recent => _recent.Contains(row.ItemKey),
        CatalogList.Favourites => row.IsFavourite,
        CatalogList.Project => row.InProject,
        _ => true,
    };

    /// <summary>The list or group with this value; All when there is none.</summary>
    private CatalogCategory Node(string? value) => Lists.Concat(Categories).FirstOrDefault(c => c.Value == value) ?? Categories[0];

    /// <summary>The star (Ctrl+D): marks the row, or takes its mark away; one list with the Library page. A row unmarked in
    /// Favourites stays in sight until the list is shown again: the same key marks it back, and never reaches another row.</summary>
    [RelayCommand]
    private void ToggleFavourite(CatalogRow? row)
    {
        if ((row ?? SelectedRow) is not { } marked)
        {
            return;
        }

        _favourites.Toggle(marked.ItemKey);
        marked.IsFavourite = _favourites.Contains(marked.ItemKey);
        Lists.Single(l => l.IsFavourites).Count = _all.Count(r => r.IsFavourite);
    }

    private void FillSources()
    {
        Fill(Sources, SchematicStrings.FilterAllSources, r => r.Source);
        Fill(Standards, SchematicStrings.FilterAllStandards, r => r.Standard);
        OnPropertyChanged(nameof(HasStandards));
    }

    private void Fill(ObservableCollection<string> choices, string all, Func<CatalogRow, string> value)
    {
        choices.Clear();
        choices.Add(all);
        foreach (var choice in _all.Select(value).Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            choices.Add(choice);
        }
    }

    /// <summary>Opens the nodes above <paramref name="node"/>, so a remembered one can be seen.</summary>
    private void Uncover(CatalogCategory? node)
    {
        foreach (var above in Categories.Where(c => node is not null && !ReferenceEquals(c, node) && c.WithAll().Contains(node)))
        {
            above.IsExpanded = true;
        }
    }

    [RelayCommand(CanExecute = nameof(IsFiltered))]
    private void ClearFilter()
    {
        SelectedSource = Sources[0];
        SelectedStandard = Standards[0];
        SelectedPins = PinRanges[0];
    }

    /// <summary>Reads the rows again: the shown tab's, or <paramref name="rows"/> for a one-list dialog (LB-12).</summary>
    public void Reload(Func<IReadOnlyList<CatalogRow>>? rows = null)
    {
        if (SelectedTab is { } tab)
        {
            Replace(tab.Rows());
        }
        else if (rows is not null)
        {
            Replace(rows());
        }
    }

    private static CatalogTab First(IReadOnlyList<CatalogTab> tabs, string start)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        if (tabs.Count == 0)
        {
            throw new ArgumentException("An Insert dialog needs a tab.", nameof(tabs));
        }

        return tabs.FirstOrDefault(t => t.Key == start) ?? tabs[0];
    }

    /// <summary>Another tab: the one left keeps its search and category while the dialog is open, the new one shows its rows
    /// as it was left (or as its memory says); a cancelled dialog remembers nothing.</summary>
    partial void OnSelectedTabChanged(CatalogTab? oldValue, CatalogTab? newValue)
    {
        if (newValue is null || ReferenceEquals(oldValue, newValue))
        {
            return;
        }

        if (oldValue is not null)
        {
            _leftTabs[oldValue.Key] = new CatalogMemory { Search = SearchText, Category = SelectedCategory?.Value, Last = SelectedRow?.Key };
        }

        var state = _leftTabs.GetValueOrDefault(newValue.Key) ?? newValue.Memory;

        _switching = true;
        try
        {
            _memory = newValue.Memory;
            Title = newValue.Title;
            SearchHint = newValue.SearchHint;
            Note = newValue.Note;
            _all = [.. newValue.Rows()];
            FillCategories();
            FillSources();
            SearchText = state.Search;
            SelectedCategory = Node(state.Category);
            Uncover(SelectedCategory);
            SelectedSource = Sources[0];
            SelectedStandard = Standards[0];
            SelectedPins = PinRanges[0];
            RotationIndex = 0;
        }
        finally
        {
            _switching = false;
        }

        ApplyFilter(state.Last);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Accept()
    {
        if (SelectedRow is not { } row)
        {
            return;
        }

        Chosen = row.Key;
        _memory.Search = SearchText;
        _memory.Category = SelectedCategory?.Value;
        _memory.Last = row.Key;
        Accepted?.Invoke(this, EventArgs.Empty);
    }

    partial void OnSearchTextChanged(string value)
    {
        if (!_switching)
        {
            ApplyFilter(SelectedRow?.Key);
        }
    }

    partial void OnNarrowOnChanged(bool value) => ApplyFilter(SelectedRow?.Key);

    partial void OnSelectedSourceChanged(string? value) => Refilter();

    partial void OnSelectedStandardChanged(string? value) => Refilter();

    partial void OnSelectedPinsChanged(CatalogPinRange? value) => Refilter();

    private void Refilter()
    {
        if (!_switching)
        {
            ApplyFilter(SelectedRow?.Key);
        }
    }

    partial void OnSelectedCategoryChanged(CatalogCategory? value)
    {
        if (!_switching)
        {
            ApplyFilter(SelectedRow?.Key);
        }
    }

    /// <summary>A search looks in every category; without one the chosen category narrows the rows. The row selected
    /// before stays selected when it still shows, else the first row is.</summary>
    private void ApplyFilter(object? keep)
    {
        var terms = CatalogSearch.Terms(SearchText);
        var node = terms.Length == 0 ? SelectedCategory : null;
        var list = node?.List ?? CatalogList.None;
        var category = list == CatalogList.None ? node?.Value : null;
        var (source, standard, pins) = (SourceFilter, StandardFilter, PinFilter);
        Rows.Clear();
        foreach (var row in list == CatalogList.Recent ? _all.OrderBy(r => _recent.RankOf(r.ItemKey)) : CatalogSearch.Find(_all, SearchText))
        {
            if (InList(row, list)
                && (category is null || row.Path.Any(l => l.Value == category))
                && (source is null || row.Source == source)
                && (standard is null || row.Standard == standard)
                && (pins is null || (row.PinCount >= pins.Least && row.PinCount <= pins.Most))
                && (!NarrowOn || _narrow is null || _narrow(row)))
            {
                Rows.Add(row);
            }
        }

        SelectedRow = Rows.FirstOrDefault(r => Equals(r.Key, keep)) ?? Rows.FirstOrDefault();
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyText));
    }
}
