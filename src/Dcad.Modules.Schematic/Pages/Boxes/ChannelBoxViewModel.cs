// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.Modules.Schematic.Pages.Boxes;

/// <summary>The groups the channels of a controller are listed in.</summary>
public enum ChannelGroup
{
    All,
    Supply,
    Inputs,
    Outputs,
    Networks,
}

/// <summary>The device a new box belongs to; <see cref="Device"/> null = a new one of the part.</summary>
public sealed record BoxDeviceChoice(DeviceId? Device, string Label)
{
    public override string ToString() => Label;
}

/// <summary>One channel of the controller in the channel dialog (CR-50).</summary>
public sealed partial class ChannelRow : ObservableObject
{
    [ObservableProperty]
    private bool _isInBox;

    /// <summary>The side of the box, by index: 0 = where its kind belongs, then <see cref="BoxSide"/>'s values.</summary>
    [ObservableProperty]
    private int _sideIndex;

    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Pins { get; init; }

    public required string Kind { get; init; }

    public required ChannelGroup Group { get; init; }

    public string Signal { get; init; } = string.Empty;

    /// <summary>Where another symbol draws it: the page and zone, or this page (it moves into the box); empty = free.</summary>
    public string Place { get; init; } = string.Empty;

    /// <summary>Drawn on another page: a channel is drawn once, so it cannot be chosen here.</summary>
    public bool IsElsewhere { get; init; }

    public bool CanChoose => !IsElsewhere;

    /// <summary>A wire is drawn to it in this box.</summary>
    public bool IsWired { get; init; }

    public string Title => Signal.Length == 0 ? Name : $"{Name} · {Signal}";

    public BoxSide? Side => SideIndex == 0 ? null : (BoxSide)(SideIndex - 1);

    public BoxFunction ToFunction() => new(Id, Side);
}

/// <summary>What the dialog was closed with.</summary>
/// <param name="Device">The device the box belongs to; null = a new one.</param>
/// <param name="OneByOne">No box: the channels are placed one by one.</param>
/// <param name="TakenOutAlone">Channels taken out of the box that have a wire are drawn alone; else their wires are removed.</param>
public sealed record ChannelBoxResult(DeviceId? Device, ValueList<BoxFunction> Functions, bool OneByOne = false, bool TakenOutAlone = false);

/// <summary>
/// CR-50: which channels of a controller a box draws, in which order and on which side - for a new box (of a new device or one whose
/// channels are partly drawn) or one on the page. A channel drawn on another page is listed with its place and cannot be chosen.
/// </summary>
public sealed partial class ChannelBoxViewModel : ObservableObject
{
    /// <summary>How many channels <see cref="AddNextCommand"/> takes.</summary>
    public const int NextCount = 8;

    private readonly ProjectDocument _document;
    private readonly IPartCatalog _catalog;
    private readonly Part _part;
    private readonly SheetId _page;
    private readonly SymbolInstance? _box;
    private List<ChannelRow> _all = [];

    [ObservableProperty]
    private BoxDeviceChoice _selectedDevice;

    [ObservableProperty]
    private string _filter = string.Empty;

    [ObservableProperty]
    private int _groupIndex;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand), nameof(MoveDownCommand), nameof(TakeOutCommand))]
    [NotifyPropertyChangedFor(nameof(HasSelectedInBox))]
    private ChannelRow? _selectedInBox;

    [ObservableProperty]
    private SymbolDef? _preview;

    /// <summary>Asked at the end when a channel with a wire was taken out: what becomes of the wire.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private bool _isAsking;

    /// <summary>A new box of <paramref name="part"/>: of <paramref name="device"/>, or (null) of a new device or one of the part with channels left.</summary>
    public ChannelBoxViewModel(ProjectDocument document, IPartCatalog catalog, SheetId page, Part part, DeviceId? device, IEnumerable<string>? chosen = null)
        : this(document, catalog, part, page, null)
    {
        if (device is { } fixedDevice)
        {
            Devices = [new BoxDeviceChoice(fixedDevice, document.Devices[fixedDevice].Tag)];
        }
        else
        {
            var fresh = DeviceTagSuggester.Suggest(catalog, part, document.Devices.Values.Select(d => d.Tag));
            Devices =
            [
                .. document.Devices.Values.Where(d => DeviceParts.MainId(d) == part.Id)
                    .Select(d => (Device: d, Free: FreeOf(d)))
                    .Where(x => x.Free > 0)
                    .OrderBy(x => x.Device.Tag, StringComparer.OrdinalIgnoreCase)
                    .Select(x => new BoxDeviceChoice(x.Device.Id, SchematicStrings.Format(SchematicStrings.BoxDeviceFree, x.Device.Tag, x.Free))),
                new BoxDeviceChoice(null, SchematicStrings.Format(SchematicStrings.ToolOptionNewDevice, fresh)),
            ];
        }

        // The next page of a controller goes on with it: the device that has channels left is offered first.
        _selectedDevice = Devices[0];
        Fill();
        foreach (var id in chosen ?? [])
        {
            if (_all.Find(r => r.Id == id) is { CanChoose: true } row)
            {
                row.IsInBox = true;
            }
        }
    }

    /// <summary>The box <paramref name="box"/> of the page.</summary>
    public ChannelBoxViewModel(ProjectDocument document, IPartCatalog catalog, SheetId page, Part part, SymbolInstance box)
        : this(document, catalog, part, page, (SymbolInstance?)box)
    {
        ArgumentNullException.ThrowIfNull(box);
        Devices = [new BoxDeviceChoice(box.DeviceId, document.Devices[box.DeviceId].Tag)];
        _selectedDevice = Devices[0];
        Fill();
    }

    private ChannelBoxViewModel(ProjectDocument document, IPartCatalog catalog, Part part, SheetId page, SymbolInstance? box)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(part);
        (_document, _catalog, _page, _part, _box) = (document, catalog, page, part, box);
        _selectedDevice = new BoxDeviceChoice(null, string.Empty);
        InBox.CollectionChanged += (_, _) => OnBoxChanged();
    }

    public IReadOnlyList<BoxDeviceChoice> Devices { get; } = [];

    public bool HasDeviceChoice => Devices.Count > 1;

    public bool IsNew => _box is null;

    public string PartText => $"{_part.Manufacturer} {_part.Mpn}".Trim();

    public string AcceptLabel => IsNew ? SchematicStrings.SymbolsPlace : SchematicStrings.UiOk;

    public static IReadOnlyList<string> Groups =>
        [SchematicStrings.BoxGroupAll, SchematicStrings.BoxGroupSupply, SchematicStrings.BoxGroupInputs, SchematicStrings.BoxGroupOutputs, SchematicStrings.BoxGroupNetworks];

    public static IReadOnlyList<string> Sides =>
        [SchematicStrings.BoxSideAuto, SchematicStrings.BoxSideLeft, SchematicStrings.BoxSideRight, SchematicStrings.BoxSideTop, SchematicStrings.BoxSideBottom];

    /// <summary>The channels the filter and the group leave, in the part's order.</summary>
    public ObservableCollection<ChannelRow> Rows { get; } = [];

    /// <summary>The channels of the box, in its order.</summary>
    public ObservableCollection<ChannelRow> InBox { get; } = [];

    public string InBoxTitle => SchematicStrings.Format(SchematicStrings.BoxInBox, InBox.Count);

    public bool HasSelectedInBox => SelectedInBox is not null;

    public string AskText => SchematicStrings.Format(SchematicStrings.BoxAskWires, string.Join(", ", TakenOutWired().Select(r => r.Name)));

    /// <summary>Every wired channel taken out has a symbol to be drawn alone with.</summary>
    public bool CanDrawAlone => TakenOutWired().All(r => SymbolResolver.Find(_document, _catalog, _part, r.Id) is not null);

    public ChannelBoxResult? Result { get; private set; }

    /// <summary>The dialog closes on it.</summary>
    public event EventHandler? Accepted;

    [RelayCommand(CanExecute = nameof(CanAccept))]
    private void Accept()
    {
        if (TakenOutWired().Count > 0)
        {
            OnPropertyChanged(nameof(AskText));
            OnPropertyChanged(nameof(CanDrawAlone));
            IsAsking = true;
            return;
        }

        Finish(new ChannelBoxResult(SelectedDevice.Device, Functions()));
    }

    private bool CanAccept() => InBox.Count > 0 && !IsAsking;

    /// <summary>No box: the channels go on the page one by one, as any part's pieces.</summary>
    [RelayCommand]
    private void OneByOne() => Finish(new ChannelBoxResult(SelectedDevice.Device, [], OneByOne: true));

    [RelayCommand]
    private void DrawAlone() => Finish(new ChannelBoxResult(SelectedDevice.Device, Functions(), TakenOutAlone: true));

    [RelayCommand]
    private void RemoveWires() => Finish(new ChannelBoxResult(SelectedDevice.Device, Functions()));

    [RelayCommand]
    private void BackToChannels() => IsAsking = false;

    /// <summary>The next free channels of the list as shown go into the box.</summary>
    [RelayCommand]
    private void AddNext()
    {
        foreach (var row in Rows.Where(r => r is { IsInBox: false, CanChoose: true, Place.Length: 0 }).Take(NextCount).ToList())
        {
            row.IsInBox = true;
        }
    }

    [RelayCommand]
    private void ClearBox()
    {
        foreach (var row in InBox.ToList())
        {
            row.IsInBox = false;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedInBox))]
    private void TakeOut()
    {
        if (SelectedInBox is { } row)
        {
            row.IsInBox = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp() => Move(-1);

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown() => Move(+1);

    private bool CanMoveUp() => SelectedInBox is { } row && InBox.IndexOf(row) > 0;

    private bool CanMoveDown() => SelectedInBox is { } row && InBox.IndexOf(row) is >= 0 and var at && at < InBox.Count - 1;

    private void Move(int by)
    {
        if (SelectedInBox is { } row)
        {
            var at = InBox.IndexOf(row);
            InBox.Move(at, at + by);
            SelectedInBox = row;
            MoveUpCommand.NotifyCanExecuteChanged();
            MoveDownCommand.NotifyCanExecuteChanged();
        }
    }

    partial void OnSelectedDeviceChanged(BoxDeviceChoice value)
    {
        if (value is not null) // a closing ComboBox empties its selection
        {
            Fill();
        }
    }

    partial void OnFilterChanged(string value) => ApplyFilter();

    partial void OnGroupIndexChanged(int value) => ApplyFilter();

    private void Finish(ChannelBoxResult result)
    {
        Result = result;
        Accepted?.Invoke(this, EventArgs.Empty);
    }

    private ValueList<BoxFunction> Functions() => ValueList.From(InBox.Select(r => r.ToFunction()));

    private List<ChannelRow> TakenOutWired() => _all.FindAll(r => r is { IsWired: true, IsInBox: false });

    private int FreeOf(Device device)
    {
        var placed = SymbolResolver.PlacedRoles(_document, _catalog, device.Id);
        return PartFunctions.Of(_document, _catalog, _part).Count(f => !placed.Contains(f.Id));
    }

    /// <summary>The rows of the device chosen: its channels, each with where it is drawn now.</summary>
    private void Fill()
    {
        foreach (var row in _all)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        InBox.Clear();
        var device = SelectedDevice.Device is { } id ? _document.Devices.GetValueOrDefault(id) : null;
        var drawn = new Dictionary<string, (Sheet Sheet, SymbolInstance Symbol)>(StringComparer.Ordinal);
        foreach (var sheet in _document.Sheets.Values)
        {
            foreach (var symbol in sheet.Symbols.Values.Where(s => s.DeviceId == device?.Id && s.Id != _box?.Id))
            {
                foreach (var function in symbol.Functions)
                {
                    drawn[function] = (sheet, symbol);
                }
            }
        }

        var wired = _box is null ? []
            : _document.Sheets[_page].WireGraphics.Values.SelectMany(g => new[] { g.Start, g.End }).OfType<PinGraphicAnchor>().Where(a => a.Symbol == _box.Id).Select(a => a.Pin).ToHashSet();
        _all = [.. PartFunctions.Of(_document, _catalog, _part).DistinctBy(f => f.Id).Select(f => Row(f, device, drawn, wired))];
        foreach (var row in _all)
        {
            row.PropertyChanged += OnRowChanged;
        }

        foreach (var item in _box?.Box ?? [])
        {
            if (_all.Find(r => r.Id == item.Id) is { } row)
            {
                row.SideIndex = item.Side is { } side ? (int)side + 1 : 0;
                row.IsInBox = true;
            }
        }

        ApplyFilter();
        OnBoxChanged();
    }

    private ChannelRow Row(PartFunction function, Device? device, Dictionary<string, (Sheet Sheet, SymbolInstance Symbol)> drawn, HashSet<LocalPinRef> wired)
    {
        FunctionTypes.TryFind(_document, _catalog, device?.Functions.GetValueOrDefault(function.Id)?.Type ?? function.Type, out var block);
        var place = string.Empty;
        var elsewhere = false;
        if (drawn.TryGetValue(function.Id, out var at))
        {
            elsewhere = at.Sheet.Id != _page;
            place = !elsewhere ? SchematicStrings.BoxOnThisPage
                : new SheetZone(at.Sheet.Number, _document.PlotFrames.TryGetValue(at.Sheet.PlotFrameId, out var frame) ? CrossReferenceBuilder.ComputeZone(frame, at.Symbol.Position) : "?").ToString();
        }

        return new ChannelRow
        {
            Id = function.Id,
            Name = function.Name.Length > 0 ? function.Name : function.Id,
            Pins = string.Join(", ", function.Points.Values.Select(p => p.Pin).Distinct()),
            Kind = block is null ? string.Empty : block.NameIn(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName),
            Group = GroupOf(block?.Io),
            Signal = device?.Functions.GetValueOrDefault(function.Id)?.Signal ?? string.Empty,
            Place = place,
            IsElsewhere = elsewhere,
            IsWired = function.Points.Values.Any(wired.Contains),
        };
    }

    private static ChannelGroup GroupOf(IoKind? kind) => kind switch
    {
        IoKind.PowerIn or IoKind.GroundIn or IoKind.SensorSupply or IoKind.SensorGround => ChannelGroup.Supply,
        IoKind.DigitalIn or IoKind.FrequencyIn or IoKind.AnalogInVoltage or IoKind.AnalogInCurrent or IoKind.AnalogInResistive => ChannelGroup.Inputs,
        IoKind.HighSideOut or IoKind.LowSideOut or IoKind.HalfBridgeOut or IoKind.PwmOut or IoKind.AnalogOut => ChannelGroup.Outputs,
        IoKind.Can or IoKind.CanFd or IoKind.Lin or IoKind.Ethernet => ChannelGroup.Networks,
        _ => ChannelGroup.All,
    };

    private void ApplyFilter()
    {
        var terms = Filter.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var group = (ChannelGroup)Math.Max(0, GroupIndex);
        Rows.Clear();
        foreach (var row in _all.Where(r => (group == ChannelGroup.All || r.Group == group)
            && terms.All(t => $"{r.Name} {r.Pins} {r.Kind} {r.Signal}".Contains(t, StringComparison.OrdinalIgnoreCase))))
        {
            Rows.Add(row);
        }
    }

    private void OnRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not ChannelRow row)
        {
            return;
        }

        if (e.PropertyName == nameof(ChannelRow.IsInBox))
        {
            if (row.IsInBox && !InBox.Contains(row))
            {
                InBox.Add(row); // at the end: the pins that are there keep their place
            }
            else if (!row.IsInBox)
            {
                InBox.Remove(row);
            }
        }
        else if (e.PropertyName == nameof(ChannelRow.SideIndex) && row.IsInBox)
        {
            OnBoxChanged();
        }
    }

    private void OnBoxChanged()
    {
        OnPropertyChanged(nameof(InBoxTitle));
        AcceptCommand.NotifyCanExecuteChanged();
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
        Preview = PreviewOf();
    }

    /// <summary>The box as it will be drawn, with its names: the preview draws no texts of a placed symbol.</summary>
    private SymbolDef? PreviewOf()
    {
        var instance = new SymbolInstance { Id = default, DeviceId = SelectedDevice.Device ?? default, Box = Functions() };
        if (InBox.Count == 0 || SymbolResolver.ForInstance(_document, _catalog, _part, instance) is not { } drawing)
        {
            return null;
        }

        var device = SelectedDevice.Device is { } id && _document.Devices.TryGetValue(id, out var known) ? known : new Device { Id = default, Tag = string.Empty };
        var said = SymbolTextFields.Of(_document, _catalog, _part, device, instance).ToDictionary(TextField.AnchorName, f => SymbolTextFields.Text(_document, _catalog, _part, device, instance, f));
        var texts = drawing.Anchors.Select(anchor => (Anchor: anchor, Text: said.GetValueOrDefault(anchor.Name, string.Empty)));
        return drawing with
        {
            Graphics = ValueList.From(drawing.Graphics.Concat(texts.Where(t => t.Text.Length > 0)
                .Select(t => (Primitive)new TextPrimitive(t.Anchor.Point, t.Text, PreviewTextMm) { HAlign = t.Anchor.HAlign }))),
        };
    }

    private const double PreviewTextMm = 2;
}
