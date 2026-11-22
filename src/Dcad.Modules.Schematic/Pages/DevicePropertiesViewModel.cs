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
using Dcad.Engine.CrossReferences;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

public sealed record DevicePinConnectionRow(
    string Pin,
    string? WireNumber,
    string? WireCsa,
    string? WireColor,
    string? FarEnd,
    WireId? WireId);

public sealed record DeviceSymbolRow(
    SheetId SheetId,
    SymbolInstanceId SymbolId,
    int SheetNumber,
    string SheetTitle,
    string Zone,
    string Role,
    Point2 Position)
{
    public string Display => string.Format(CultureInfo.InvariantCulture, "Page {0} ({1}) · Zone {2} · {3}", SheetNumber, SheetTitle, Zone, Role);
}

/// <summary>
/// DL-01, SR-DEV-01: Full record of a device: tag, description, location, part, connections, and placed symbols.
/// </summary>
public sealed partial class DevicePropertiesViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly DeviceId _deviceId;
    private readonly IUiHost? _host;

    [ObservableProperty]
    private string _tag;

    [ObservableProperty]
    private string _description;

    [ObservableProperty]
    private string _location;

    [ObservableProperty]
    private string _partId;

    [ObservableProperty]
    private string _partDescription = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private DeviceSymbolRow? _selectedSymbol;

    [ObservableProperty]
    private DevicePinConnectionRow? _selectedConnection;

    public ObservableCollection<DevicePinConnectionRow> Connections { get; } = [];

    public ObservableCollection<DeviceSymbolRow> Symbols { get; } = [];

    public event EventHandler? Applied;

    public DevicePropertiesViewModel(DocumentStore store, DeviceId deviceId, IUiHost? host = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _deviceId = deviceId;
        _host = host;

        var doc = store.Current;
        var device = doc.Devices[deviceId];

        _tag = device.Tag;
        _description = device.Description ?? string.Empty;
        _location = device.Location ?? string.Empty;
        _partId = device.PartId.Value;

        var catalog = store.Context.Parts;
        if (PartResolver.TryResolve(doc, catalog, device.PartId, out var part))
        {
            PartDescription = part.Description ?? part.Mpn;
            PopulateConnections(doc, device, part, catalog);
        }

        PopulateSymbols(doc, device);
    }

    private void PopulateConnections(ProjectDocument doc, Device device, Part part, IPartCatalog catalog)
    {
        var derived = DerivedModel.For(doc, catalog);
        var nets = derived.Nets;

        foreach (var pin in PartPins.Enumerate(part, device.DynamicPinCount))
        {
            var pinRef = new PinRef(device.Id, pin.Port, pin.Pin);
            var wire = doc.Wires.Values.FirstOrDefault(w => w.A == pinRef || w.B == pinRef);
            if (wire is not null)
            {
                var farEndRef = wire.A == pinRef ? wire.B : wire.A;
                var farEndText = doc.Devices.TryGetValue(farEndRef.Device, out var farDev)
                    ? $"{farDev.Tag}.{farEndRef.Pin}"
                    : "—";

                Connections.Add(new DevicePinConnectionRow(
                    pin.ToString(),
                    wire.Number,
                    WireSizes.Format(wire.CsaMm2, doc.Settings.WireSizeDisplay),
                    wire.Color,
                    farEndText,
                    wire.Id));
            }
            else
            {
                Connections.Add(new DevicePinConnectionRow(
                    pin.ToString(),
                    "—",
                    null,
                    null,
                    "—",
                    null));
            }
        }
    }

    private void PopulateSymbols(ProjectDocument doc, Device device)
    {
        var templates = doc.Sheets.Values
            .Where(s => doc.SheetTemplates.ContainsKey(s.TemplateId))
            .ToDictionary(s => s.Id, s => doc.SheetTemplates[s.TemplateId]);

        foreach (var s in doc.Sheets.Values.OrderBy(sh => sh.Number))
        {
            foreach (var sym in s.Symbols.Values.Where(sym => sym.DeviceId == device.Id))
            {
                var zone = templates.TryGetValue(s.Id, out var tmpl)
                    ? CrossReferenceBuilder.ComputeZone(tmpl, sym.Position)
                    : "?";
                var role = !string.IsNullOrEmpty(sym.SymbolId) ? sym.SymbolId : "Primary";
                Symbols.Add(new DeviceSymbolRow(s.Id, sym.Id, s.Number, s.Title, zone, role, sym.Position));
            }
        }
    }

    [RelayCommand]
    public void GoToSymbol(DeviceSymbolRow? row)
    {
        var target = row ?? SelectedSymbol;
        if (target is not null && _host is not null)
        {
            SchematicPages.For(_host).NavigateTo(target.SheetId, target.Position, EntityRef.Of(target.SymbolId));
            Applied?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    public void GoToWire(DevicePinConnectionRow? row)
    {
        var target = row ?? SelectedConnection;
        if (target?.WireId is { } wireId && _host is not null)
        {
            _host.Selection.SelectEntities(new SelectionTarget { Wires = ImmutableHashSet.Create(wireId) });
            _host.RevealSelection();
            Applied?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    public void Apply()
    {
        var trimmedTag = Tag.Trim();
        if (string.IsNullOrWhiteSpace(trimmedTag))
        {
            ErrorMessage = SchematicStrings.ErrTagEmpty;
            return;
        }

        var doc = _store.Current;
        var device = doc.Devices[_deviceId];

        var commands = new List<IDocumentCommand>();

        var trimmedDesc = Description.Trim();
        var trimmedLoc = Location.Trim();
        var newTag = trimmedTag != device.Tag ? trimmedTag : device.Tag;

        if (trimmedTag != device.Tag)
        {
            if (doc.Devices.Values.Any(d => d.Id != _deviceId && string.Equals(d.Tag, trimmedTag, StringComparison.OrdinalIgnoreCase)))
            {
                ErrorMessage = SchematicStrings.Format(SchematicStrings.ErrTagTaken, trimmedTag);
                return;
            }

            commands.Add(new RenameDeviceTag(_deviceId, trimmedTag));
        }

        if (trimmedDesc != device.Description || trimmedLoc != (device.Location ?? string.Empty))
        {
            commands.Add(new UpdateDevice(device with
            {
                Tag = newTag,
                Description = trimmedDesc,
                Location = string.IsNullOrEmpty(trimmedLoc) ? null : trimmedLoc,
            }));
        }

        if (commands.Count > 0)
        {
            var tx = new Transaction(SchematicStrings.Format(SchematicStrings.UndoEdit, trimmedTag), commands);
            var result = _store.Execute(tx);
            if (!result.Succeeded)
            {
                // A rejected edit keeps the dialog open with the reason; closing would lose the user's input silently.
                ErrorMessage = string.Join("; ", result.Errors.Select(e => e.Message));
                return;
            }
        }

        Applied?.Invoke(this, EventArgs.Empty);
    }
}
