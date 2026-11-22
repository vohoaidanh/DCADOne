// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Engine;
using Dcad.Modules.Schematic.Ribbon;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// DL-03: Full properties of a wire: number, signal name, CSA, color, and endpoints with navigation.
/// </summary>
public sealed partial class WirePropertiesViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly WireId _wireId;
    private readonly IUiHost? _host;

    [ObservableProperty]
    private string _number;

    [ObservableProperty]
    private string _signalName;

    [ObservableProperty]
    private string _csa;

    [ObservableProperty]
    private string _color;

    [ObservableProperty]
    private string _endA;

    [ObservableProperty]
    private string _endB;

    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>CR-24: the usual sizes, as the project shows them (mm² or AWG).</summary>
    public IReadOnlyList<string> CsaOptions { get; }

    private readonly WireSizeDisplay _display;
    private readonly string _openedCsa;
    private readonly double _openedCsaMm2;

    public event EventHandler? Applied;

    public WirePropertiesViewModel(DocumentStore store, WireId wireId, IUiHost? host = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _wireId = wireId;
        _host = host;

        var doc = store.Current;
        var wire = doc.Wires[wireId];

        _number = wire.Number;
        _signalName = wire.SignalName ?? string.Empty;
        _display = doc.Settings.WireSizeDisplay;
        CsaOptions = WireDefaultEdits.Csas(_display);
        _csa = _openedCsa = WireSizes.Format(wire.CsaMm2, _display);
        _openedCsaMm2 = wire.CsaMm2;
        _color = wire.Color;

        _endA = FormatPin(doc, wire.A);
        _endB = FormatPin(doc, wire.B);
    }

    private static string FormatPin(ProjectDocument doc, PinRef pin)
    {
        var tag = doc.Devices.TryGetValue(pin.Device, out var dev) ? dev.Tag : pin.Device.ToString();
        return $"{tag}.{pin.Pin}";
    }

    [RelayCommand]
    public void GoToEndA()
    {
        NavigateToPin(AEnd: true);
    }

    [RelayCommand]
    public void GoToEndB()
    {
        NavigateToPin(AEnd: false);
    }

    private void NavigateToPin(bool AEnd)
    {
        if (_host is null)
        {
            return;
        }

        var doc = _store.Current;
        var wire = doc.Wires[_wireId];
        var pin = AEnd ? wire.A : wire.B;

        // Find symbol on any sheet that has this pin
        foreach (var sheet in doc.Sheets.Values.OrderBy(s => s.Number))
        {
            if (sheet.Symbols.Values.FirstOrDefault(s => s.DeviceId == pin.Device) is { } sym)
            {
                SchematicPages.For(_host).NavigateTo(sheet.Id, sym.Position, EntityRef.Of(sym.Id));
                Applied?.Invoke(this, EventArgs.Empty);
                return;
            }
        }
    }

    [RelayCommand]
    public void Apply()
    {
        var trimmedNum = Number.Trim();
        if (string.IsNullOrWhiteSpace(trimmedNum))
        {
            ErrorMessage = SchematicStrings.ErrWireNumberEmpty;
            return;
        }

        // CR-24: read in the project's unit; left as opened, the stored size stays exactly as it was (an AWG name is rounded).
        var csaValue = _openedCsaMm2;
        if (Csa.Trim() != _openedCsa && !WireSizes.TryParse(Csa, out csaValue, _display))
        {
            ErrorMessage = SchematicStrings.Format(SchematicStrings.ErrWireCsa, Csa);
            return;
        }

        var trimmedColor = Color.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(trimmedColor))
        {
            ErrorMessage = SchematicStrings.ErrWireColourEmpty;
            return;
        }

        var doc = _store.Current;
        var wire = doc.Wires[_wireId];

        var updated = wire with
        {
            Number = trimmedNum,
            SignalName = string.IsNullOrWhiteSpace(SignalName) ? null : SignalName.Trim(),
            CsaMm2 = csaValue,
            Color = trimmedColor,
        };

        if (updated != wire && _store.Execute(new UpdateWire(updated)) is { Succeeded: false } rejected)
        {
            // A rejected edit keeps the dialog open with the reason; closing would lose the user's input silently.
            ErrorMessage = string.Join("; ", rejected.Errors.Select(e => e.Message));
            return;
        }

        Applied?.Invoke(this, EventArgs.Empty);
    }
}

