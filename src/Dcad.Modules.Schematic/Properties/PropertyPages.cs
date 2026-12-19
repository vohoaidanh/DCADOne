// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Properties;

/// <summary>A pin of a device and the wire on it, for the Connections page.</summary>
public sealed record DevicePinConnectionRow(string Pin, string WireNumber, string Size, string Colour, string FarEnd, WireId? WireId);

/// <summary>A placed symbol of a device, for the Symbols page.</summary>
public sealed record DeviceSymbolRow(SheetId SheetId, SymbolInstanceId SymbolId, Point2 Position, string Page, string Zone, string Role);

/// <summary>
/// D-109: the Properties dialog's own pages of one device (DL-01): its pins with the wires on them, and where its symbols
/// are placed; "Go to" shows one and closes the dialog.
/// </summary>
public sealed partial class DeviceLinksViewModel : ObservableObject, IPropertyPageContent
{
    private readonly IUiHost _host;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GoToWireCommand))]
    private DevicePinConnectionRow? _selectedConnection;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GoToSymbolCommand))]
    private DeviceSymbolRow? _selectedSymbol;

    public DeviceLinksViewModel(IUiHost host, ProjectDocument document, IPartCatalog catalog, DeviceId deviceId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        _host = host;
        var device = document.Devices[deviceId];
        if (DeviceParts.TryBody(document, catalog, device, out var part))
        {
            Connections = [.. DevicePins.Of(device, part).Select(pin => Row(document, new PinRef(device.Id, pin.Port, pin.Pin), pin.ToString()))];
        }

        Symbols = [.. document.Sheets.Values.OrderBy(s => s.Number).SelectMany(sheet => sheet.Symbols.Values.Where(s => s.DeviceId == device.Id).Select(s => new DeviceSymbolRow(
            sheet.Id,
            s.Id,
            s.Position,
            SchematicStrings.Format(SchematicStrings.LinksPage, sheet.Number, sheet.Title),
            document.PlotFrames.TryGetValue(sheet.PlotFrameId, out var template) ? CrossReferenceBuilder.ComputeZone(template, s.Position) : "?",
            s.IsBox ? SchematicStrings.Format(SchematicStrings.BoxChannels, s.Box.Count) : s.Function ?? string.Empty)))];
    }

    public event EventHandler? CloseRequested;

    public IReadOnlyList<DevicePinConnectionRow> Connections { get; } = [];

    public IReadOnlyList<DeviceSymbolRow> Symbols { get; }

    private static DevicePinConnectionRow Row(ProjectDocument document, PinRef pin, string name)
    {
        if (document.Wires.Values.FirstOrDefault(w => w.A == pin || w.B == pin) is not { } wire)
        {
            return new DevicePinConnectionRow(name, "—", string.Empty, string.Empty, string.Empty, null);
        }

        var far = wire.A == pin ? wire.B : wire.A;
        var farText = document.Devices.TryGetValue(far.Device, out var other) ? $"{other.Tag}.{far.Port}.{far.Pin}" : "—";
        return new DevicePinConnectionRow(name, wire.Number, WireSizes.Format(wire.CsaMm2, document.Settings.WireSizeDisplay), wire.Color, farText, wire.Id);
    }

    private bool CanGoToWire() => SelectedConnection?.WireId is not null;

    [RelayCommand(CanExecute = nameof(CanGoToWire))]
    private void GoToWire()
    {
        if (SelectedConnection?.WireId is { } wireId)
        {
            _host.Selection.SelectEntities(new SelectionTarget { Wires = ImmutableHashSet.Create(wireId) });
            _host.RevealSelection();
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private bool CanGoToSymbol() => SelectedSymbol is not null;

    [RelayCommand(CanExecute = nameof(CanGoToSymbol))]
    private void GoToSymbol()
    {
        if (SelectedSymbol is { } row)
        {
            SchematicPages.For(_host).NavigateTo(row.SheetId, row.Position, EntityRef.Of(row.SymbolId));
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}

/// <summary>D-109: the Properties dialog's own page of one wire: its two ends, each with "Go to".</summary>
public sealed partial class WireEndsViewModel : ObservableObject, IPropertyPageContent
{
    private readonly IUiHost _host;
    private readonly DocumentStore _store;
    private readonly WireId _wireId;

    public WireEndsViewModel(IUiHost host, DocumentStore store, WireId wireId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(store);
        _host = host;
        _store = store;
        _wireId = wireId;
        var document = store.Current;
        var wire = document.Wires[wireId];
        EndA = Text(document, wire.A);
        EndB = Text(document, wire.B);
    }

    public event EventHandler? CloseRequested;

    public string EndA { get; }

    public string EndB { get; }

    private static string Text(ProjectDocument document, PinRef pin) =>
        document.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"?.{pin.Port}.{pin.Pin}";

    [RelayCommand]
    private void GoToEndA() => GoTo(a: true);

    [RelayCommand]
    private void GoToEndB() => GoTo(a: false);

    private void GoTo(bool a)
    {
        var document = _store.Current;
        if (!document.Wires.TryGetValue(_wireId, out var wire))
        {
            return;
        }

        var pin = a ? wire.A : wire.B;
        foreach (var sheet in document.Sheets.Values.OrderBy(s => s.Number))
        {
            if (sheet.Symbols.Values.FirstOrDefault(s => s.DeviceId == pin.Device) is { } symbol)
            {
                SchematicPages.For(_host).NavigateTo(sheet.Id, symbol.Position, EntityRef.Of(symbol.Id));
                CloseRequested?.Invoke(this, EventArgs.Empty);
                return;
            }
        }
    }
}
