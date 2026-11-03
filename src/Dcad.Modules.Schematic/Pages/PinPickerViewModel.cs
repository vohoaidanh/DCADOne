// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One pin in the pin picker: "TAG.PORT.PIN", the part's pin name, and the sheets it is drawn on.</summary>
public sealed record PinChoice(PinRef Pin, string Label, string Name, string Sheets)
{
    public override string ToString() => Label;
}

/// <summary>
/// The searchable pin list (docs/07-ui-ux.md section 6, option 3): pick a cross-sheet wire's other pin without
/// switching sheets. Every pin of every device, sorted by tag; <see cref="Filter"/> keeps pins matching all its
/// terms (tag.port.pin, pin name, device description); <see cref="Accept"/> sets <see cref="Result"/>.
/// </summary>
public sealed partial class PinPickerViewModel : ObservableObject
{
    private readonly List<(PinChoice Choice, string Haystack)> _all;

    [ObservableProperty]
    private string _filter = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private PinChoice? _selectedPin;

    /// <param name="exclude">The pin the wire starts on (not offered as its other end).</param>
    public PinPickerViewModel(ProjectDocument document, IPartCatalog catalog, PinRef? exclude = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        _all = [];
        foreach (var device in document.Devices.Values.OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            if (!PartResolver.TryResolve(document, catalog, device.PartId, out var part))
            {
                continue;
            }

            var symbols = document.Sheets.Values.OrderBy(s => s.Number)
                .SelectMany(s => s.Symbols.Values.Where(x => x.DeviceId == device.Id).Select(x => (s.Number, Symbol: x)))
                .ToList();
            foreach (var local in PartPins.Enumerate(part, device.DynamicPinCount))
            {
                var pin = new PinRef(device.Id, local.Port, local.Pin);
                if (pin == exclude)
                {
                    continue;
                }

                var name = PartPins.FindPinDef(part, local)?.Name ?? string.Empty;
                var sheets = symbols.Where(x => Shows(document, catalog, part, x.Symbol, local)).Select(x => x.Number).Distinct().ToList();
                var choice = new PinChoice(
                    pin,
                    $"{device.Tag}.{local.Port}.{local.Pin}",
                    name,
                    sheets.Count == 0 ? SchematicStrings.PinPickerNotDrawn : string.Join(", ", sheets));
                _all.Add((choice, $"{choice.Label} {name} {device.Description}"));
            }
        }

        ApplyFilter();
    }

    public ObservableCollection<PinChoice> Pins { get; } = [];

    /// <summary>The accepted pin; null until <see cref="Accept"/> (or when cancelled).</summary>
    public PinRef? Result { get; private set; }

    /// <summary>Raised by <see cref="Accept"/>; the dialog closes on it.</summary>
    public event EventHandler? Accepted;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Accept()
    {
        if (SelectedPin is null)
        {
            return;
        }

        Result = SelectedPin.Pin;
        Accepted?.Invoke(this, EventArgs.Empty);
    }

    private bool HasSelection() => SelectedPin is not null;

    partial void OnFilterChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var terms = Filter.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Pins.Clear();
        foreach (var (choice, haystack) in _all)
        {
            if (terms.All(t => haystack.Contains(t, StringComparison.OrdinalIgnoreCase)))
            {
                Pins.Add(choice);
            }
        }

        if (SelectedPin is null || !Pins.Contains(SelectedPin))
        {
            SelectedPin = Pins.Count == 1 ? Pins[0] : null;
        }
    }

    private static bool Shows(ProjectDocument document, IPartCatalog catalog, Part part, SymbolInstance symbol, LocalPinRef pin) =>
        symbol.PinSubset.Count > 0
            ? symbol.PinSubset.Contains(pin)
            : symbol.SymbolId is not { } id || SymbolResolver.Find(document, catalog, part, id) is not { } definition || definition.PinAnchors.Any(a => a.Pin == pin);
}
