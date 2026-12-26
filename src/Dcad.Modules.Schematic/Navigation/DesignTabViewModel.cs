// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine;
using Dcad.Engine.Connectivity;
using Dcad.Engine.CrossReferences;
using Dcad.Engine.Devices;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

public enum DesignGrouping
{
    Category,
    Location,
    None,
}

public enum DesignFilter
{
    All,
    NotPlaced,
    OpenPins,
    ThisPage,

    /// <summary>Devices whose part is a template, a derived part or a symbol's plain part (SF-07).</summary>
    NoRealPart,
}

/// <summary>The words of the Devices navigator's grouping list.</summary>
public static class DesignGroupingText
{
    public static readonly Avalonia.Data.Converters.IValueConverter Converter =
        new Avalonia.Data.Converters.FuncValueConverter<DesignGrouping, string>(grouping => Of(grouping));

    public static string Of(DesignGrouping grouping) => grouping switch
    {
        DesignGrouping.Location => SchematicStrings.DesignGroupingLocation,
        DesignGrouping.None => SchematicStrings.DesignGroupingNone,
        _ => SchematicStrings.DesignGroupingCategory,
    };
}

/// <summary>CR-45: one segment of the Devices navigator - the devices by a filter, or (no filter) the derived signals.</summary>
public sealed record DesignView(DesignFilter? Filter, string Label, string Tip);

/// <summary>The words of the Devices navigator's segments.</summary>
public static class DesignFilterText
{
    public static string Of(DesignFilter filter) => filter switch
    {
        DesignFilter.NotPlaced => SchematicStrings.DesignFilterNotPlaced,
        DesignFilter.OpenPins => SchematicStrings.DesignFilterOpenPins,
        DesignFilter.ThisPage => SchematicStrings.DesignFilterThisPage,
        DesignFilter.NoRealPart => SchematicStrings.DesignFilterNoRealPart,
        _ => SchematicStrings.DesignFilterAll,
    };

    public static string TipOf(DesignFilter filter) => filter switch
    {
        DesignFilter.NotPlaced => SchematicStrings.DesignFilterNotPlacedTip,
        DesignFilter.OpenPins => SchematicStrings.DesignFilterOpenPinsTip,
        DesignFilter.ThisPage => SchematicStrings.DesignFilterThisPageTip,
        DesignFilter.NoRealPart => SchematicStrings.DeviceNoRealPart,
        _ => SchematicStrings.DesignFilterAllTip,
    };
}

/// <summary>
/// MD-02: one piece of a device in the tree - a role placed (one row per symbol) or free, or a group of pins (placed by
/// one symbol, or free by I/O kind). Free rows put the piece in hand; placed rows jump to it.
/// </summary>
public sealed record DesignFunctionNode(
    DeviceId Device,
    string Name,
    string PinText,
    string? Location,
    bool IsFree,
    string? Role,
    IReadOnlyList<LocalPinRef> Pins,
    SheetId? SheetId,
    SymbolInstanceId? Symbol,
    Point2 Position)
{
    /// <summary>Where the piece is drawn (<c>1/D4</c>), or that it is free.</summary>
    public string Where => Location ?? SchematicStrings.DesignFunctionFree;

    /// <summary>A free role piece (a contact not drawn yet) is dragged onto a page (CR-10).</summary>
    public bool CanDrag => IsFree && Role is not null;

    /// <summary>P8: the name of the piece's block ("Changeover contact"); empty for a group of pins.</summary>
    public string TypeName { get; init; } = string.Empty;
}

/// <summary>How much of a device is drawn: every piece, some, or none (the dot of its row, CR-10).</summary>
public enum DevicePlacement
{
    Full,
    Partial,
    None,
}

public sealed partial class DesignDeviceNode : ObservableObject
{
    public required DeviceId Id { get; init; }

    public required string Tag { get; init; }

    /// <summary>The device's own description (empty when it has none).</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>The part's maker and number, or its id when the part is unknown.</summary>
    public required string PartText { get; init; }

    /// <summary>SY-21: placed and wired, open pins, or drawn nowhere.</summary>
    public required DeviceStatusKind Status { get; init; }

    public string? StatusDetail { get; init; }

    /// <summary>MD-02: the device's pieces, placed and free.</summary>
    public ObservableCollection<DesignFunctionNode> Functions { get; init; } = [];

    /// <summary>Free role pieces (contacts not drawn yet).</summary>
    public int FreeCount { get; init; }

    /// <summary>Free pins on no role (an ECU's unused channels).</summary>
    public int FreePins { get; init; }

    /// <summary>The device's part stands in for a real one: a template, a derived part or a symbol's plain part (SF-07).</summary>
    public bool IsGeneric { get; init; }

    /// <summary>The row's dot: every piece drawn, some, or none.</summary>
    public DevicePlacement Placement => Status == DeviceStatusKind.NotPlaced ? DevicePlacement.None
        : FreeCount > 0 ? DevicePlacement.Partial : DevicePlacement.Full;

    public bool IsFullyPlaced => Placement == DevicePlacement.Full;

    public bool IsPartlyPlaced => Placement == DevicePlacement.Partial;

    public bool IsNotPlaced => Placement == DevicePlacement.None;

    public bool HasOpenPins => Status == DeviceStatusKind.OpenPins;

    public bool HasPieces => Functions.Count > 0;

    /// <summary>MD-02: "1 free", "4 pins free"; empty when nothing is free.</summary>
    public string FreeText => FreeCount > 0
        ? DesignTabViewModel.Fill(SchematicStrings.DesignFreeCount, FreeCount)
        : FreePins == 1 ? SchematicStrings.DesignFreePin
        : FreePins > 1 ? DesignTabViewModel.Fill(SchematicStrings.DesignFreePins, FreePins) : string.Empty;

    public bool HasFreeText => FreeText.Length > 0;

    /// <summary>The part, the status detail, and for a generic device that no real part is assigned.</summary>
    public string Tip => string.Join(" · ", new[] { PartText, StatusDetail, IsGeneric ? SchematicStrings.DeviceNoRealPart : null }
        .Where(t => !string.IsNullOrEmpty(t)));

    [ObservableProperty]
    private bool _isExpanded;

    /// <summary>The device is the tree's selection (one device at a time).</summary>
    [ObservableProperty]
    private bool _isSelected;
}

public sealed partial class DesignGroupNode : ObservableObject
{
    public required string Title { get; init; }

    public required ObservableCollection<DesignDeviceNode> Devices { get; init; }

    public int Count => Devices.Count;

    [ObservableProperty]
    private bool _isExpanded = true;
}

public sealed record DesignSignalNode(
    NetId Id,
    string SignalName,
    int WireCount,
    int PinCount,
    IReadOnlyList<string> Members,
    IReadOnlyList<WireId> WireIds)
{
    public string Summary => SchematicStrings.Format(SchematicStrings.DesignSignalSummary, SignalName, WireCount, PinCount);
    public string PinListText => string.Join(", ", Members);
}

/// <summary>
/// The Devices navigator (SC-NAV-02, SC-NAV-04, CR-10): every device as a tree - device ▸ its pieces - grouped, filtered,
/// and the derived signals. A free piece is put in hand or dragged onto a page.
/// </summary>
public sealed partial class DesignTabViewModel : ObservableObject
{
    private readonly IUiHost _host;

    /// <summary>The groups the user folded, by title: a rebuild makes new rows.</summary>
    private readonly HashSet<string> _folded = new(StringComparer.Ordinal);
    private DocumentStore? _attachedStore;
    private IReadOnlyDictionary<DeviceId, IReadOnlyList<FunctionPlacement>> _functions = new Dictionary<DeviceId, IReadOnlyList<FunctionPlacement>>();
    private bool _mirroring;

    /// <summary>The Signals list is shown instead of the devices (the *Signals* segment).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedView))]
    private bool _showsSignals;

    [ObservableProperty]
    private DesignGrouping _grouping = DesignGrouping.Category;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedView), nameof(FilterCount), nameof(IsFiltered))]
    private DesignFilter _filter = DesignFilter.All;

    /// <summary>The funnel: the segments are shown. What they filter stays on while they are not, and the funnel counts it.</summary>
    [ObservableProperty]
    private bool _showsFilters = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilterCount), nameof(IsFiltered))]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private DesignDeviceNode? _selectedDevice;

    [ObservableProperty]
    private DesignSignalNode? _selectedSignal;

    public ObservableCollection<DesignGroupNode> Groups { get; } = [];

    public ObservableCollection<DesignSignalNode> Signals { get; } = [];

    public IReadOnlyList<DesignGrouping> GroupingOptions { get; } =
        [DesignGrouping.Category, DesignGrouping.Location, DesignGrouping.None];

    /// <summary>CR-45: the segments - the filters of the devices, then the signals.</summary>
    public IReadOnlyList<DesignView> Views { get; } =
    [
        .. new[] { DesignFilter.All, DesignFilter.NotPlaced, DesignFilter.OpenPins, DesignFilter.ThisPage, DesignFilter.NoRealPart }
            .Select(f => new DesignView(f, DesignFilterText.Of(f), DesignFilterText.TipOf(f))),
        new DesignView(null, SchematicStrings.DevicesSignals, SchematicStrings.DevicesSignalsTip),
    ];

    public DesignView? SelectedView
    {
        get => Views.First(v => ShowsSignals ? v.Filter is null : v.Filter == Filter);
        set
        {
            if (value?.Filter is { } filter)
            {
                SetFilter(filter);
            }
            else if (value is not null)
            {
                ShowsSignals = true;
            }
        }
    }

    /// <summary>How many things narrow the list: the filter and the search text.</summary>
    public int FilterCount => (Filter == DesignFilter.All ? 0 : 1) + (IsSearching ? 1 : 0);

    public bool IsFiltered => FilterCount > 0;

    private bool IsSearching => !string.IsNullOrWhiteSpace(SearchText);

    public DesignTabViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;

        host.StoreChanged += (_, _) => Attach(host.Store);
        Attach(host.Store);

        SchematicPages.For(host).DesignFilterRequested += filter => SetFilter(filter);

        // LB-12: a part's description, its pieces and the generic mark can come from the catalog.
        host.Library.Changed += (_, _) => Rebuild();

        host.ActiveDocumentChanged += (_, _) =>
        {
            if (Filter == DesignFilter.ThisPage)
            {
                Rebuild();
            }
        };

        host.Selection.Changed += (_, _) =>
        {
            if (!ReferenceEquals(host.Selection.ChangeOrigin, this))
            {
                MirrorSelection(host.Selection.Devices);
            }
        };
    }

    public void ReportProblem(string message) => _host.Report(message, MessageSeverity.Warning);

    public void SetFilter(DesignFilter filter)
    {
        Filter = filter;
        ShowsSignals = false;
    }

    public void SelectDevice(DeviceId id)
    {
        ShowsSignals = false;
        foreach (var group in Groups)
        {
            if (group.Devices.FirstOrDefault(d => d.Id == id) is { } match)
            {
                group.IsExpanded = true;
                SelectedDevice = match;
                match.IsExpanded = true;
                break;
            }
        }
    }

    partial void OnGroupingChanged(DesignGrouping value) => Rebuild();

    partial void OnFilterChanged(DesignFilter value) => Rebuild();

    partial void OnSearchTextChanged(string value) => Rebuild();

    partial void OnSelectedDeviceChanged(DesignDeviceNode? oldValue, DesignDeviceNode? newValue)
    {
        oldValue?.IsSelected = false;
        newValue?.IsSelected = true;
        var value = newValue;
        if (_mirroring || value is null)
        {
            return;
        }

        _host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(value.Id) }, origin: this);
    }

    private void MirrorSelection(IReadOnlySet<DeviceId> devices)
    {
        _mirroring = true;
        try
        {
            if (devices.Count == 1)
            {
                var id = devices.First();
                SelectedDevice = Groups.SelectMany(g => g.Devices).FirstOrDefault(d => d.Id == id);
            }
            else
            {
                SelectedDevice = null;
            }
        }
        finally
        {
            _mirroring = false;
        }
    }

    private void Attach(DocumentStore? store)
    {
        if (_attachedStore is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _attachedStore = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Rebuild();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        Rebuild();
    }

    public void Rebuild()
    {
        Signals.Clear();

        if (_attachedStore is not { } store)
        {
            Groups.Clear();
            SelectedDevice = null;
            return;
        }

        var doc = store.Current;
        var catalog = store.Context.Parts;
        var statuses = DeviceStatus.Of(doc, catalog);
        _functions = FunctionPlacements.All(doc, catalog);

        var selected = SelectedDevice?.Id;
        var expanded = Groups.SelectMany(g => g.Devices).Where(d => d.IsExpanded).Select(d => d.Id).ToHashSet();
        Groups.Clear();
        RebuildDevices(doc, catalog, statuses);
        RebuildSignals(doc, catalog);

        // A rebuild makes new rows: the selection and the open devices follow by id, without publishing anything.
        foreach (var node in Groups.SelectMany(g => g.Devices).Where(d => expanded.Contains(d.Id)))
        {
            node.IsExpanded = true;
        }

        _mirroring = true;
        try
        {
            SelectedDevice = selected is { } id ? Groups.SelectMany(g => g.Devices).FirstOrDefault(d => d.Id == id) : null;
        }
        finally
        {
            _mirroring = false;
        }
    }

    private void RebuildDevices(
        ProjectDocument doc,
        IPartCatalog catalog,
        Dictionary<DeviceId, DeviceStatus> statuses)
    {
        var activeSheetId = GetActiveSheetId(doc);

        var query = doc.Devices.Values.AsEnumerable();

        if (IsSearching)
        {
            var search = SearchText.Trim();
            query = query.Where(d =>
                d.Tag.Contains(search, StringComparison.OrdinalIgnoreCase)
                || DeviceParts.MainText(d).Contains(search, StringComparison.OrdinalIgnoreCase)
                || (d.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (Filter == DesignFilter.NotPlaced)
        {
            // MD-02: not fully placed - drawn nowhere, or a role piece (a contact) still free. Free pins of a connector or
            // an ECU do not count: those are often drawn in part on purpose.
            query = query.Where(d => (statuses.TryGetValue(d.Id, out var s) && s.Kind == DeviceStatusKind.NotPlaced)
                || _functions.GetValueOrDefault(d.Id)?.Any(f => f.Role is not null && f.IsFree) == true);
        }
        else if (Filter == DesignFilter.OpenPins)
        {
            query = query.Where(d => statuses.TryGetValue(d.Id, out var s) && s.Kind == DeviceStatusKind.OpenPins);
        }
        else if (Filter == DesignFilter.ThisPage && activeSheetId is { } pageId && doc.Sheets.TryGetValue(pageId, out var sheet))
        {
            var placedOnPage = sheet.Symbols.Values.Select(s => s.DeviceId).ToHashSet();
            query = query.Where(d => placedOnPage.Contains(d.Id));
        }
        else if (Filter == DesignFilter.NoRealPart)
        {
            query = query.Where(DeviceParts.LacksPart);
        }

        var filteredDevices = query.OrderBy(d => d.Tag, StringComparer.Ordinal).ToList();

        DesignDeviceNode BuildDeviceNode(Device dev)
        {
            var status = statuses.TryGetValue(dev.Id, out var st) ? st : new DeviceStatus(DeviceStatusKind.NotPlaced, null);
            var known = DeviceParts.TryMain(doc, catalog, dev, out var part);
            var pieces = _functions.GetValueOrDefault(dev.Id) ?? [];
            return new DesignDeviceNode
            {
                Id = dev.Id,
                Tag = dev.Tag,
                Description = dev.Description ?? string.Empty,
                PartText = known ? string.Join(" ", new[] { part!.Manufacturer, part.Mpn }.Where(t => !string.IsNullOrWhiteSpace(t))) : DeviceParts.MainText(dev),
                Functions = new ObservableCollection<DesignFunctionNode>(FunctionNodes(doc, catalog, dev.Id, pieces)),
                FreeCount = pieces.Count(f => f.Role is not null && f.IsFree),
                FreePins = pieces.Count(f => f.Role is null && f.IsFree),
                Status = status.Kind,
                StatusDetail = status.Detail,
                IsGeneric = DeviceParts.LacksPart(dev),
            };
        }

        if (Grouping == DesignGrouping.Category)
        {
            var groups = filteredDevices.GroupBy(d =>
            {
                if (DeviceParts.TryBody(doc, catalog, d, out var p))
                {
                    return CategoryNames.Of(catalog, p.Group);
                }

                return SchematicStrings.DesignGroupOther;
            }).OrderBy(g => g.Key, StringComparer.Ordinal);

            foreach (var g in groups)
            {
                AddGroup(g.Key, g.Select(BuildDeviceNode));
            }
        }
        else if (Grouping == DesignGrouping.Location)
        {
            var groups = filteredDevices.GroupBy(d =>
                string.IsNullOrWhiteSpace(d.Location) ? SchematicStrings.DesignNoLocation : d.Location
            ).OrderBy(g => g.Key, StringComparer.Ordinal);

            foreach (var g in groups)
            {
                AddGroup(g.Key, g.Select(BuildDeviceNode));
            }
        }
        else
        {
            AddGroup(SchematicStrings.DesignGroupNone, filteredDevices.Select(BuildDeviceNode));
        }
    }

    /// <summary>A folded group stays folded through a rebuild; a search shows every group it finds something in.</summary>
    private void AddGroup(string title, IEnumerable<DesignDeviceNode> devices)
    {
        var group = new DesignGroupNode
        {
            Title = title,
            Devices = new ObservableCollection<DesignDeviceNode>(devices),
            IsExpanded = IsSearching || !_folded.Contains(title),
        };
        group.PropertyChanged += (_, _) =>
        {
            if (group.IsExpanded)
            {
                _folded.Remove(title);
            }
            else
            {
                _folded.Add(title);
            }
        };
        Groups.Add(group);
    }

    /// <summary>Fills the one placeholder of a translated string (the module's way; no CompositeFormat per string).</summary>
    internal static string Fill(string format, object value) =>
        SchematicStrings.Format(format, value);

    /// <summary>MD-02: the tree rows of a device's pieces.</summary>
    private static IEnumerable<DesignFunctionNode> FunctionNodes(ProjectDocument doc, IPartCatalog catalog, DeviceId device, IReadOnlyList<FunctionPlacement> pieces)
    {
        var language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        string TypeOf(FunctionPlacement piece) =>
            piece.Type is { } type && FunctionTypes.TryFind(doc, catalog, type, out var block) ? block.NameIn(language) : string.Empty;
        Point2 At(FunctionLocation p) =>
            doc.Sheets.TryGetValue(p.Sheet, out var sheet) && sheet.Symbols.TryGetValue(p.Symbol, out var symbol) ? symbol.Position : Point2.Origin;
        foreach (var piece in pieces.Where(p => p.Role is not null))
        {
            if (piece.IsFree)
            {
                yield return new DesignFunctionNode(device, piece.Role!, piece.PinText, null, true, piece.Role, piece.Pins, null, null, Point2.Origin) { TypeName = TypeOf(piece) };
                continue;
            }

            foreach (var placement in piece.Placements)
            {
                yield return new DesignFunctionNode(device, piece.Role!, piece.PinText, placement.Location.ToString(), false, piece.Role, piece.Pins, placement.Sheet, placement.Symbol, At(placement)) { TypeName = TypeOf(piece) };
            }
        }

        var pins = pieces.Where(p => p.Role is null).ToList();
        foreach (var bySymbol in pins.SelectMany(p => p.Placements.Select(at => (Piece: p, At: at))).GroupBy(x => x.At.Symbol))
        {
            var at = bySymbol.First().At;
            var list = bySymbol.Select(x => x.Piece.Pins[0]).ToList();
            yield return new DesignFunctionNode(device, Fill(SchematicStrings.DesignPinRange, string.Join(", ", list.Select(p => p.Pin))), string.Empty, at.Location.ToString(), false, null, list, at.Sheet, at.Symbol, At(at));
        }

        // Pins in no function (an ECU's channels are functions, ADR 0023 §8): one free group.
        var free = pins.Where(p => p.IsFree).Select(p => p.Pins[0]).ToList();
        if (free.Count > 0)
        {
            var range = Fill(SchematicStrings.DesignPinRange, string.Join(", ", free.Take(6).Select(p => p.Pin)) + (free.Count > 6 ? ", …" : string.Empty));
            yield return new DesignFunctionNode(device, range, Fill(SchematicStrings.DesignFreeCount, free.Count), null, true, null, free, null, null, Point2.Origin);
        }
    }

    /// <summary>MD-02: a free piece goes in hand on the active page; a placed one is shown.</summary>
    [RelayCommand]
    public void OpenFunction(DesignFunctionNode? node)
    {
        if (node is null)
        {
            return;
        }

        if (!node.IsFree && node.SheetId is { } sheet && node.Symbol is { } symbol)
        {
            SchematicPages.For(_host).Navigation.NavigateTo(sheet, node.Position, EntityRef.Of(symbol));
        }
        else if (node.Role is { } role)
        {
            SchematicPages.For(_host).Placing.PlaceDevice(node.Device, role);
        }
        else
        {
            // The free pins of a part with no piece for them: the generated box of the device (ADR 0023: a drawing never
            // makes a piece the part lacks).
            SchematicPages.For(_host).Placing.PlaceDevice(node.Device);
        }
    }

    private void RebuildSignals(ProjectDocument doc, IPartCatalog catalog)
    {
        var derived = DerivedModel.For(doc, catalog);
        var query = derived.Nets.All.AsEnumerable();

        if (IsSearching)
        {
            var search = SearchText.Trim();
            query = query.Where(n =>
                n.SignalName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || n.Members.Any(m => m.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        foreach (var net in query.OrderBy(n => n.SignalName, StringComparer.Ordinal))
        {
            Signals.Add(new DesignSignalNode(
                net.Id,
                net.SignalName,
                net.WireIds.Count,
                net.Members.Count,
                net.Members.Select(m => m.ToString()).ToList(),
                net.WireIds));
        }
    }

    private SheetId? GetActiveSheetId(ProjectDocument doc)
    {
        if (_host.ActiveDocument is { } active && active.Kind == PageDocumentKind.KindId && Guid.TryParse(active.Key, out var guid))
        {
            var id = new SheetId(guid);
            if (doc.Sheets.ContainsKey(id))
            {
                return id;
            }
        }

        return doc.Sheets.Values.OrderBy(s => s.Number).FirstOrDefault()?.Id;
    }

    // Commands

    [RelayCommand]
    public void PlaceDevice(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is not null)
        {
            SchematicPages.For(_host).Placing.PlaceDevice(target.Id);
        }
    }

    [RelayCommand]
    public async Task ShowLocationsAsync(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is not null)
        {
            await SchematicPages.For(_host).Navigation.ShowAllLocationsAsync(target.Id).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// CR-37 b: *Assign part…* - the devices selected (when the row is one of them) or the row's device get a part: one device through
    /// Change part, several at once (<see cref="DeviceActions.AssignPartAsync"/>).
    /// </summary>
    [RelayCommand]
    public async Task AssignPartAsync(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is null)
        {
            return;
        }

        var selected = _host.Selection.Devices;
        IReadOnlyList<DeviceId> devices = selected.Contains(target.Id) && selected.Count > 1 ? [.. selected] : [target.Id];
        await SchematicPages.For(_host).Devices.AssignPartAsync(devices).ConfigureAwait(true);
    }

    /// <summary>
    /// P8 (ADR 0023 §3, EPLAN): *Add function…* - a device with no part takes one more function of a block, asked for with the
    /// blocks as answers (CR-30); it shows unplaced under the device, to be dragged onto a page.
    /// </summary>
    [RelayCommand]
    public void AddFunction(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is null || _attachedStore is not { } store || !store.Current.Devices.TryGetValue(target.Id, out var device) || !DeviceParts.LacksPart(device))
        {
            return;
        }

        var language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var blocks = store.Context.Parts.FunctionTypes.Concat(store.Current.LocalFunctionTypes.Values).DistinctBy(b => b.Id)
            .Where(b => b.Io is null && !ConnectionDevices.IsConnection(b.Id))
            .OrderBy(b => b.NameIn(language), StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        _host.Ask("ADDFUNCTION", Fill(SchematicStrings.DevicesAddFunctionPrompt, device.Tag), [.. blocks.Select(b => new CommandValue(b.Id.Value, b.NameIn(language)))], answer =>
        {
            var typed = answer.Trim();
            var block = blocks.FirstOrDefault(b => string.Equals(b.Id.Value, typed, StringComparison.OrdinalIgnoreCase))
                ?? blocks.FirstOrDefault(b => string.Equals(b.NameIn(language), typed, StringComparison.OrdinalIgnoreCase));
            if (block is null || !store.Current.Devices.TryGetValue(device.Id, out var now))
            {
                if (typed.Length > 0)
                {
                    _host.Report(Fill(SchematicStrings.DevicesAddFunctionUnknown, typed), MessageSeverity.Warning);
                }

                return null;
            }

            var (id, function) = SymbolFirst.Function(now, block);
            var result = store.Execute(new AddFunction(device.Id, id, function));
            if (!result.Succeeded)
            {
                _host.Report(string.Join("; ", result.Errors.Select(e => e.Message)), MessageSeverity.Warning);
            }

            return null;
        });
    }

    [RelayCommand]
    public void SelectOnPage(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is null || _attachedStore is not { } store)
        {
            return;
        }

        var doc = store.Current;
        var activeSheetId = GetActiveSheetId(doc);
        if (activeSheetId is { } sheetId && doc.Sheets.TryGetValue(sheetId, out var sheet))
        {
            if (sheet.Symbols.Values.FirstOrDefault(s => s.DeviceId == target.Id) is { } sym)
            {
                SchematicPages.For(_host).Navigation.NavigateTo(sheetId, sym.Position, EntityRef.Of(sym.Id));
                return;
            }
        }

        // Otherwise the first piece drawn anywhere.
        if (target.Functions.FirstOrDefault(f => f.SheetId is not null && f.Symbol is not null) is { SheetId: { } firstSheet, Symbol: { } firstSymbol } first)
        {
            SchematicPages.For(_host).Navigation.NavigateTo(firstSheet, first.Position, EntityRef.Of(firstSymbol));
        }
    }

    [RelayCommand]
    public void DuplicateDevice(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is null || _attachedStore is not { } store)
        {
            return;
        }

        var doc = store.Current;
        if (!doc.Devices.TryGetValue(target.Id, out var source))
        {
            return;
        }

        var catalog = store.Context.Parts;
        var existingTags = doc.Devices.Values.Select(d => d.Tag);
        var nextTag = DeviceParts.TryBody(doc, catalog, source, out var part)
            ? DeviceTagSuggester.Suggest(catalog, part, existingTags)
            : DeviceTagSuggester.Suggest(catalog, ProductGroupId.Generic, existingTags);
        var newDevice = DeviceParts.NewLike(source, new DeviceId(Guid.NewGuid()), nextTag);

        if (Report(store.Execute(new AddDevice(newDevice))))
        {
            SelectDevice(newDevice.Id);
        }
    }

    [RelayCommand]
    public void DeleteDevice(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is null || _attachedStore is not { } store)
        {
            return;
        }

        Report(store.Execute(new DeleteDevice(target.Id)));
    }

    /// <summary>A rejected command is said, never dropped silently.</summary>
    private bool Report(CommandResult result)
    {
        if (!result.Succeeded)
        {
            _host.Report(string.Join("; ", result.Errors.Select(e => e.Message)), MessageSeverity.Error);
        }

        return result.Succeeded;
    }

    [RelayCommand]
    public void HighlightSignal(DesignSignalNode? signal)
    {
        var target = signal ?? SelectedSignal;
        if (target is null)
        {
            return;
        }

        var wireIds = target.WireIds.ToImmutableHashSet();
        if (wireIds.IsEmpty)
        {
            return;
        }

        _host.Selection.SelectEntities(new SelectionTarget { Wires = wireIds });
        _host.RevealSelection();
    }
}
