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
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;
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

/// <summary>The words of the Design tab's filter list.</summary>
public static class DesignFilterText
{
    public static readonly Avalonia.Data.Converters.IValueConverter Converter =
        new Avalonia.Data.Converters.FuncValueConverter<DesignFilter, string>(filter => Of(filter));

    public static string Of(DesignFilter filter) => filter switch
    {
        DesignFilter.NotPlaced => SchematicStrings.DesignFilterNotPlaced,
        DesignFilter.OpenPins => SchematicStrings.DesignFilterOpenPins,
        DesignFilter.ThisPage => SchematicStrings.DesignFilterThisPage,
        DesignFilter.NoRealPart => SchematicStrings.DesignFilterNoRealPart,
        _ => SchematicStrings.DesignFilterAll,
    };
}

public sealed record DesignSymbolNode(
    SheetId SheetId,
    SymbolInstanceId SymbolId,
    Point2 Position,
    int SheetNumber,
    string SheetTitle,
    string Zone,
    string Role)
{
    public string Label => string.Format(CultureInfo.InvariantCulture, "Page {0} · [{1}] ({2})", SheetNumber, Zone, Role);
}

public sealed record DesignPinNode(
    string PinName,
    string? NetName,
    bool IsWired)
{
    public string Label => IsWired
        ? string.Format(CultureInfo.InvariantCulture, "{0} → {1}", PinName, NetName ?? "wired")
        : string.Format(CultureInfo.InvariantCulture, "{0} (open)", PinName);
}

public sealed partial class DesignDeviceNode : ObservableObject
{
    public required DeviceId Id { get; init; }
    public required string Tag { get; init; }
    public required string PartName { get; init; }
    public required string StatusGlyph { get; init; }
    public string? StatusDetail { get; init; }
    public required ObservableCollection<DesignSymbolNode> Symbols { get; init; }
    public required ObservableCollection<DesignPinNode> Pins { get; init; }

    /// <summary>The device's part stands in for a real one: a template, a derived part or a symbol's plain part (SF-07).</summary>
    public bool IsGeneric { get; init; }

    public string Label => (IsGeneric ? "◇ " : string.Empty) + (string.IsNullOrEmpty(PartName) ? Tag : $"{Tag} ({PartName})");

    /// <summary>The status detail, and for a generic device that no real part is assigned.</summary>
    public string? Tip => IsGeneric
        ? string.IsNullOrEmpty(StatusDetail) ? SchematicStrings.DeviceNoRealPart : $"{StatusDetail} · {SchematicStrings.DeviceNoRealPart}"
        : StatusDetail;

    [ObservableProperty]
    private bool _isExpanded;
}

public sealed partial class DesignGroupNode : ObservableObject
{
    public required string Title { get; init; }
    public required ObservableCollection<DesignDeviceNode> Devices { get; init; }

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
    public string Summary => string.Format(CultureInfo.InvariantCulture, "{0} ({1} wires, {2} pins)", SignalName, WireCount, PinCount);
    public string PinListText => string.Join(", ", Members);
}

/// <summary>
/// The Design tab view model (SC-NAV-02, SC-NAV-04): hierarchical devices and derived signals.
/// </summary>
public sealed partial class DesignTabViewModel : ObservableObject
{
    private readonly IUiHost _host;
    private DocumentStore? _attachedStore;
    private bool _mirroring;

    [ObservableProperty]
    private int _selectedSubTabIndex;

    [ObservableProperty]
    private DesignGrouping _grouping = DesignGrouping.Category;

    [ObservableProperty]
    private DesignFilter _filter = DesignFilter.All;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private DesignDeviceNode? _selectedDevice;

    [ObservableProperty]
    private DesignSignalNode? _selectedSignal;

    public ObservableCollection<DesignGroupNode> Groups { get; } = [];

    public ObservableCollection<DesignSignalNode> Signals { get; } = [];

    public IReadOnlyList<DesignGrouping> GroupingOptions { get; } =
        [DesignGrouping.Category, DesignGrouping.Location, DesignGrouping.None];

    public IReadOnlyList<DesignFilter> FilterOptions { get; } =
        [DesignFilter.All, DesignFilter.NotPlaced, DesignFilter.OpenPins, DesignFilter.ThisPage, DesignFilter.NoRealPart];

    public DesignTabViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;

        host.StoreChanged += (_, _) => Attach(host.Store);
        Attach(host.Store);

        SchematicPages.For(host).DesignFilterRequested += filter => SetFilter(filter);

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
        SelectedSubTabIndex = 0;
    }

    public void SelectDevice(DeviceId id)
    {
        SelectedSubTabIndex = 0;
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

    partial void OnSelectedDeviceChanged(DesignDeviceNode? value)
    {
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
        Groups.Clear();
        Signals.Clear();

        if (_attachedStore is not { } store)
        {
            return;
        }

        var doc = store.Current;
        var catalog = store.Context.Parts;
        var statuses = DeviceStatus.Of(doc, catalog);

        RebuildDevices(doc, catalog, statuses);
        RebuildSignals(doc, catalog);
    }

    private void RebuildDevices(
        ProjectDocument doc,
        IPartCatalog catalog,
        Dictionary<DeviceId, DeviceStatus> statuses)
    {
        var activeSheetId = GetActiveSheetId(doc);

        var query = doc.Devices.Values.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var search = SearchText.Trim();
            query = query.Where(d =>
                d.Tag.Contains(search, StringComparison.OrdinalIgnoreCase)
                || d.PartId.Value.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (d.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (Filter == DesignFilter.NotPlaced)
        {
            query = query.Where(d => statuses.TryGetValue(d.Id, out var s) && s.Glyph == "○");
        }
        else if (Filter == DesignFilter.OpenPins)
        {
            query = query.Where(d => statuses.TryGetValue(d.Id, out var s) && s.Glyph == "⚠");
        }
        else if (Filter == DesignFilter.ThisPage && activeSheetId is { } pageId && doc.Sheets.TryGetValue(pageId, out var sheet))
        {
            var placedOnPage = sheet.Symbols.Values.Select(s => s.DeviceId).ToHashSet();
            query = query.Where(d => placedOnPage.Contains(d.Id));
        }
        else if (Filter == DesignFilter.NoRealPart)
        {
            query = query.Where(d => PartResolver.TryResolve(doc, catalog, d.PartId, out var generic) && PartTemplates.IsGeneric(generic));
        }

        var filteredDevices = query.OrderBy(d => d.Tag, StringComparer.Ordinal).ToList();

        var templates = doc.Sheets.Values
            .Where(s => doc.SheetTemplates.ContainsKey(s.TemplateId))
            .ToDictionary(s => s.Id, s => doc.SheetTemplates[s.TemplateId]);

        var nets = DerivedModel.For(doc, catalog).Nets;

        DesignDeviceNode BuildDeviceNode(Device dev)
        {
            var status = statuses.TryGetValue(dev.Id, out var st) ? st : new DeviceStatus("○", null);
            var partName = PartResolver.TryResolve(doc, catalog, dev.PartId, out var part)
                ? (part.Description ?? part.Id.Value)
                : dev.PartId.Value;

            // Symbols
            var symbols = new List<DesignSymbolNode>();
            foreach (var s in doc.Sheets.Values.OrderBy(sh => sh.Number))
            {
                foreach (var sym in s.Symbols.Values.Where(sym => sym.DeviceId == dev.Id))
                {
                    var zone = templates.TryGetValue(s.Id, out var tmpl)
                        ? CrossReferenceBuilder.ComputeZone(tmpl, sym.Position)
                        : "?";
                    var role = !string.IsNullOrEmpty(sym.SymbolId) ? sym.SymbolId : "Primary";
                    symbols.Add(new DesignSymbolNode(s.Id, sym.Id, sym.Position, s.Number, s.Title, zone, role));
                }
            }

            // Pins
            var pins = new List<DesignPinNode>();
            if (part is not null)
            {
                foreach (var p in PartPins.Enumerate(part, dev.DynamicPinCount))
                {
                    var pinRef = new PinRef(dev.Id, p.Port, p.Pin);
                    var net = nets.TryGetByPin(pinRef);
                    var isWired = net is not null;
                    pins.Add(new DesignPinNode(p.ToString(), net?.SignalName, isWired));
                }
            }

            return new DesignDeviceNode
            {
                Id = dev.Id,
                Tag = dev.Tag,
                PartName = partName,
                StatusGlyph = status.Glyph,
                StatusDetail = status.Detail,
                IsGeneric = part is not null && PartTemplates.IsGeneric(part),
                Symbols = new ObservableCollection<DesignSymbolNode>(symbols),
                Pins = new ObservableCollection<DesignPinNode>(pins),
            };
        }

        if (Grouping == DesignGrouping.Category)
        {
            var groups = filteredDevices.GroupBy(d =>
            {
                if (PartResolver.TryResolve(doc, catalog, d.PartId, out var p))
                {
                    return SchematicStrings.PartCategoryName(p.Category);
                }

                return "Other";
            }).OrderBy(g => g.Key, StringComparer.Ordinal);

            foreach (var g in groups)
            {
                Groups.Add(new DesignGroupNode
                {
                    Title = g.Key,
                    Devices = new ObservableCollection<DesignDeviceNode>(g.Select(BuildDeviceNode)),
                });
            }
        }
        else if (Grouping == DesignGrouping.Location)
        {
            var groups = filteredDevices.GroupBy(d =>
                string.IsNullOrWhiteSpace(d.Location) ? SchematicStrings.DesignNoLocation : d.Location
            ).OrderBy(g => g.Key, StringComparer.Ordinal);

            foreach (var g in groups)
            {
                Groups.Add(new DesignGroupNode
                {
                    Title = g.Key,
                    Devices = new ObservableCollection<DesignDeviceNode>(g.Select(BuildDeviceNode)),
                });
            }
        }
        else
        {
            Groups.Add(new DesignGroupNode
            {
                Title = SchematicStrings.DesignGroupNone,
                Devices = new ObservableCollection<DesignDeviceNode>(filteredDevices.Select(BuildDeviceNode)),
            });
        }
    }

    private void RebuildSignals(ProjectDocument doc, IPartCatalog catalog)
    {
        var derived = DerivedModel.For(doc, catalog);
        var query = derived.Nets.All.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(SearchText))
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
            SchematicPages.For(_host).PlaceDevice(target.Id);
        }
    }

    [RelayCommand]
    public async Task ShowLocationsAsync(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is not null)
        {
            await SchematicPages.For(_host).ShowAllLocationsAsync(target.Id).ConfigureAwait(true);
        }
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
                SchematicPages.For(_host).NavigateTo(sheetId, sym.Position, EntityRef.Of(sym.Id));
                return;
            }
        }

        // Otherwise jump to first available symbol
        if (target.Symbols.FirstOrDefault() is { } firstSym)
        {
            SchematicPages.For(_host).NavigateTo(firstSym.SheetId, firstSym.Position, EntityRef.Of(firstSym.SymbolId));
        }
    }

    [RelayCommand]
    public void NavigateToSymbol(DesignSymbolNode? symbol)
    {
        if (symbol is not null)
        {
            SchematicPages.For(_host).NavigateTo(symbol.SheetId, symbol.Position, EntityRef.Of(symbol.SymbolId));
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
        var nextTag = PartResolver.TryResolve(doc, catalog, source.PartId, out var part)
            ? DeviceTagSuggester.Suggest(part, existingTags)
            : DeviceTagSuggester.Suggest(PartCategory.Generic, existingTags);
        var newDevice = new Device
        {
            Id = new DeviceId(Guid.NewGuid()),
            Tag = nextTag,
            PartId = source.PartId,
            Description = source.Description,
            Location = source.Location,
            ParentId = source.ParentId,
        };

        store.Execute(new AddDevice(newDevice));
        SelectDevice(newDevice.Id);
    }

    [RelayCommand]
    public void DeleteDevice(DesignDeviceNode? node)
    {
        var target = node ?? SelectedDevice;
        if (target is null || _attachedStore is not { } store)
        {
            return;
        }

        store.Execute(new DeleteDevice(target.Id));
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
