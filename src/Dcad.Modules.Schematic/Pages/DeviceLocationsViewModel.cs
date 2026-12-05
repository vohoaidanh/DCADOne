// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// XR-07: One symbol location row in the "Show all locations" dialog.
/// </summary>
public sealed record DeviceLocationRow(
    SheetId SheetId,
    int SheetNumber,
    string SheetTitle,
    string Zone,
    string Role,
    Point2 Position,
    SymbolInstanceId SymbolId,
    bool IsCurrent);

/// <summary>
/// XR-07, SR-DEV-05: View model for listing all placed symbols of a device across sheets and jumping to them.
/// </summary>
public sealed partial class DeviceLocationsViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly DeviceId _deviceId;

    [ObservableProperty]
    private string _deviceTag = string.Empty;

    [ObservableProperty]
    private string _partDescription = string.Empty;

    [ObservableProperty]
    private ValueList<DeviceLocationRow> _locations = [];

    [ObservableProperty]
    private DeviceLocationRow? _selectedLocation;

    public event EventHandler<DeviceLocationRow>? JumpRequested;

    public DeviceLocationsViewModel(DocumentStore store, DeviceId deviceId, SheetId? currentSheetId = null, SymbolInstanceId? currentSymbolId = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _deviceId = deviceId;

        var doc = store.Current;
        if (doc.Devices.TryGetValue(deviceId, out var dev))
        {
            DeviceTag = dev.Tag;
            PartDescription = DeviceParts.MainText(dev);
        }

        var rows = new List<DeviceLocationRow>();
        var templates = doc.Sheets.Values
            .Where(s => doc.PlotFrames.ContainsKey(s.PlotFrameId))
            .ToDictionary(s => s.Id, s => doc.PlotFrames[s.PlotFrameId]);

        foreach (var sheet in doc.Sheets.Values.OrderBy(s => s.Number))
        {
            foreach (var symbol in sheet.Symbols.Values.Where(s => s.DeviceId == deviceId))
            {
                var zone = templates.TryGetValue(sheet.Id, out var template)
                    ? CrossReferenceBuilder.ComputeZone(template, symbol.Position)
                    : "?";
                var role = !string.IsNullOrEmpty(symbol.SymbolId) ? symbol.SymbolId
                    : symbol.Library is { } library ? $"{library.Value} ({string.Join(", ", symbol.Binding.Values)})"
                    : symbol.PinSubset.Count > 0 ? string.Join(", ", symbol.PinSubset) : "Primary";
                var isCurrent = currentSheetId == sheet.Id && currentSymbolId == symbol.Id;
                rows.Add(new DeviceLocationRow(
                    sheet.Id,
                    sheet.Number,
                    sheet.Title,
                    zone,
                    role,
                    symbol.Position,
                    symbol.Id,
                    isCurrent));
            }
        }

        Locations = ValueList.From(rows);
        SelectedLocation = rows.FirstOrDefault(r => r.IsCurrent) ?? rows.FirstOrDefault();
    }

    [RelayCommand]
    private void GoTo()
    {
        if (SelectedLocation is { } selected)
        {
            JumpRequested?.Invoke(this, selected);
        }
    }
}
