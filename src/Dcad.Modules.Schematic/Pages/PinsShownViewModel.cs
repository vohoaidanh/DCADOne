// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One pin of the device in the Pins shown dialog: whether this symbol draws it, its name, its wires, and the
/// pages where another symbol of the device draws it.</summary>
public sealed partial class PinShownRow : ObservableObject
{
    [ObservableProperty]
    private bool _isShown;

    public PinShownRow(LocalPinRef pin, string name, int wires, string elsewhere, bool shown)
    {
        Pin = pin;
        Name = name;
        Wires = wires;
        Elsewhere = elsewhere;
        _isShown = shown;
    }

    public LocalPinRef Pin { get; }

    public string Label => $"{Pin.Port}.{Pin.Pin}";

    public string Name { get; }

    public int Wires { get; }

    public string WiresText => Wires == 0 ? "—" : Wires.ToString(CultureInfo.InvariantCulture);

    public string Elsewhere { get; }
}

/// <summary>
/// SR-SYM-06 (CR-28): which pins of its device a drawn-by-dcad symbol (a box) shows - a list of the device's pins with
/// check boxes instead of typing PORT.PIN lists. A device drawn in pieces shows some pins here and others on other
/// pages; the list says where each pin is drawn already and how many wires it has. Every pin checked = all (also the
/// pins the part gets later). One undo step (<see cref="SetSymbolPins"/>).
/// </summary>
public sealed partial class PinsShownViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly SheetId _sheet;
    private readonly SymbolInstanceId _symbol;

    [ObservableProperty]
    private string? _error;

    public PinsShownViewModel(DocumentStore store, SheetId sheet, SymbolInstanceId symbol)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _sheet = sheet;
        _symbol = symbol;
        var document = store.Current;
        var catalog = store.Context.Parts;
        var instance = document.Sheets[sheet].Symbols[symbol];
        var device = document.Devices[instance.DeviceId];
        DeviceTag = device.Tag;
        if (!PartResolver.TryResolve(document, catalog, device.PartId, out var part))
        {
            return;
        }

        // Where the device's other symbols draw each pin (page numbers).
        var elsewhere = new Dictionary<LocalPinRef, SortedSet<int>>();
        foreach (var page in document.Sheets.Values)
        {
            foreach (var other in page.Symbols.Values.Where(s => s.DeviceId == device.Id && s.Id != symbol))
            {
                foreach (var pin in SymbolResolver.ShownPins(document, catalog, part, device, other))
                {
                    if (!elsewhere.TryGetValue(pin, out var pages))
                    {
                        elsewhere[pin] = pages = [];
                    }

                    pages.Add(page.Number);
                }
            }
        }

        var shown = instance.PinSubset.Count == 0 ? null : instance.PinSubset.ToHashSet();
        foreach (var pin in PartPins.Enumerate(part, device.DynamicPinCount))
        {
            var reference = new PinRef(device.Id, pin.Port, pin.Pin);
            var wires = document.Wires.Values.Count(w => w.A == reference || w.B == reference);
            var pages = elsewhere.TryGetValue(pin, out var found) ? string.Join(", ", found) : string.Empty;
            Rows.Add(new PinShownRow(pin, PartPins.FindPinDef(part, pin)?.Name ?? string.Empty, wires, pages, shown?.Contains(pin) ?? true));
        }
    }

    public string DeviceTag { get; } = string.Empty;

    public string Title => SchematicStrings.Format(SchematicStrings.PinsShownTitle, DeviceTag);

    public ObservableCollection<PinShownRow> Rows { get; } = [];

    /// <summary>Raised once the pins are set (or the dialog is cancelled).</summary>
    public event EventHandler? Closed;

    [RelayCommand]
    private void All() => Set(_ => true);

    [RelayCommand]
    private void None() => Set(_ => false);

    /// <summary>Only the pins that have a wire.</summary>
    [RelayCommand]
    private void Wired() => Set(r => r.Wires > 0);

    /// <summary>The pins no other symbol of the device draws yet.</summary>
    [RelayCommand]
    private void NotElsewhere() => Set(r => r.Elsewhere.Length == 0);

    private void Set(Func<PinShownRow, bool> shown)
    {
        foreach (var row in Rows)
        {
            row.IsShown = shown(row);
        }
    }

    [RelayCommand]
    private void Apply()
    {
        var chosen = Rows.Where(r => r.IsShown).Select(r => r.Pin).ToList();
        if (chosen.Count == 0)
        {
            Error = SchematicStrings.PinsShownNone;
            return;
        }

        // Every pin = all of them (the subset is empty), so pins the part gets later are shown too.
        var subset = chosen.Count == Rows.Count ? ValueList<LocalPinRef>.Empty : ValueList.From(chosen);
        var result = _store.Execute(new SetSymbolPins(_sheet, _symbol, subset));
        if (!result.Succeeded)
        {
            Error = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);
}
