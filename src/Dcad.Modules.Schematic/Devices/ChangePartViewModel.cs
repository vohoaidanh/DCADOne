// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Devices;
using Dcad.Modules.Schematic.Navigation;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>One old pin of the device and the new pin it becomes; null = it goes.</summary>
public sealed partial class PinMapRow(LocalPinRef oldPin, string label, IReadOnlyList<string> choices, Action changed) : ObservableObject
{
    [ObservableProperty]
    private string? _selectedNew = string.Empty;

    public LocalPinRef OldPin { get; } = oldPin;

    public string Label { get; } = label;

    public IReadOnlyList<string> Choices { get; } = choices;

    partial void OnSelectedNewChanged(string? value) => changed();
}

/// <summary>
/// Change part (docs/ui schematic.md section 10.4, CMD-CHGPART): pick a part, map old pins to new ones, auto-matched by id
/// then by name. Wires on pins that go are listed and must be confirmed; they are never deleted silently.
/// </summary>
public sealed partial class ChangePartViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly Device _device;
    private readonly Part _oldPart;
    private readonly List<Part> _all;
    private readonly IReadOnlyList<DeviceFunction> _pieces;
    private readonly Dictionary<PartId, bool> _compatible = [];
    private List<LocalPinRef> _newPins = [];
    private IReadOnlyList<WireId> _dropped = [];
    private bool _matching;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    private Part? _selectedPart;

    /// <summary>Only parts of the same category with at least as many pins (SF-07); on when the dialog opens.</summary>
    [ObservableProperty]
    private bool _compatibleOnly = true;

    [ObservableProperty]
    private string _droppedWires = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private bool _hasDroppedWires;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    private bool _confirmDrop;

    [ObservableProperty]
    private string? _error;

    public ChangePartViewModel(DocumentStore store, DeviceId deviceId, IEnumerable<Part> offered)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(offered);
        _store = store;
        _device = store.Current.Devices[deviceId];
        if (!PartResolver.TryResolve(store.Current, store.Context.Parts, _device.PartId, out var oldPart))
        {
            throw new ArgumentException($"Device '{_device.Tag}' has an unknown part.", nameof(deviceId));
        }

        _oldPart = oldPart;
        _pieces = DeviceFunctions.Of(store.Current, store.Context.Parts, deviceId);
        _all = offered.Where(p => p.Id != _device.PartId).ToList();
        Filter();
    }

    /// <summary>The device's tag and part, for the title line.</summary>
    public string DeviceLabel => $"{_device.Tag}  ·  {_device.PartId}";

    public ObservableCollection<Part> Parts { get; } = [];

    public ObservableCollection<PinMapRow> Rows { get; } = [];

    /// <summary>Raised when the part was changed; the dialog closes.</summary>
    public event EventHandler? Applied;

    /// <summary>What a pin map row offers for "this pin goes".</summary>
    public static string NoPin => SchematicStrings.ChangePartPinGoes;

    partial void OnSearchChanged(string value) => Filter();

    partial void OnCompatibleOnlyChanged(bool value) => Filter();

    /// <summary>
    /// The same category, at least as many pins as the device's part has now, and room for every piece the device has
    /// placed, kind by kind (MD-07: a relay with three contacts drawn is not offered a two-contact relay).
    /// </summary>
    private bool IsCompatible(Part part)
    {
        if (!_compatible.TryGetValue(part.Id, out var compatible))
        {
            compatible = part.Category == _oldPart.Category
                && PartPins.Enumerate(part, 0).Count() >= PartPins.Enumerate(_oldPart, _device.DynamicPinCount).Count()
                && DeviceFunctions.CanHold(_pieces, DeviceFunctions.RolesOf(_store.Current, _store.Context.Parts, part));
            _compatible[part.Id] = compatible;
        }

        return compatible;
    }

    partial void OnSelectedPartChanged(Part? value)
    {
        ApplyCommand.NotifyCanExecuteChanged();
        Rows.Clear();
        ConfirmDrop = false;
        if (value is null)
        {
            _newPins = [];
            UpdateDropped();
            return;
        }

        _newPins = [.. PartPins.Enumerate(value, 0)];
        var choices = _newPins.Select(p => p.ToString()).Prepend(NoPin).ToList();
        var oldPins = PartPins.Enumerate(_oldPart, _device.DynamicPinCount).ToList();
        var matches = Match(oldPins, value);
        _matching = true;
        foreach (var old in oldPins)
        {
            var row = new PinMapRow(old, Describe(_oldPart, old), choices, UpdateDropped);
            row.SelectedNew = matches.TryGetValue(old, out var pin) ? pin.ToString() : NoPin;
            Rows.Add(row);
        }

        _matching = false;
        UpdateDropped();
    }

    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply()
    {
        if (SelectedPart is not { } part)
        {
            return;
        }

        var result = _store.Execute(new ChangeDevicePart(_device.Id, part.Id, PinMap(), ConfirmDrop));
        if (result.Succeeded)
        {
            Applied?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            Error = string.Join(" ", result.Errors.Select(e => e.Message));
        }
    }

    private bool CanApply() => SelectedPart is not null && (!HasDroppedWires || ConfirmDrop);

    private ValueDictionary<LocalPinRef, LocalPinRef> PinMap()
    {
        var byLabel = _newPins.ToDictionary(p => p.ToString(), StringComparer.Ordinal);
        return ValueDictionary.Create(Rows
            .Where(r => r.SelectedNew is { } label && byLabel.ContainsKey(label))
            .Select(r => new KeyValuePair<LocalPinRef, LocalPinRef>(r.OldPin, byLabel[r.SelectedNew!])));
    }

    private void UpdateDropped()
    {
        if (_matching)
        {
            return;
        }

        var document = _store.Current;
        var map = PinMap();
        var wires = SelectedPart is null ? [] : ChangeDevicePart.WiresOnDroppedPins(document, _device.Id, map);
        Error = null;

        // A confirmation covers the wires it was given for.
        if (!wires.SequenceEqual(_dropped))
        {
            ConfirmDrop = false;
        }

        _dropped = wires;
        DroppedWires = string.Join(", ", wires.Select(id => document.Wires[id].Number));
        HasDroppedWires = wires.Count > 0;
    }

    /// <summary>Narrows the list in place: a selected part that still matches never leaves it, so its pin map stays.</summary>
    private void Filter()
    {
        var terms = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var matching = _all.Where(p => (!CompatibleOnly || IsCompatible(p)) && terms.All(t => PartItem.Matches(p, t))).ToList();
        var ids = matching.Select(p => p.Id).ToHashSet();
        for (var i = Parts.Count - 1; i >= 0; i--)
        {
            if (!ids.Contains(Parts[i].Id))
            {
                Parts.RemoveAt(i);
            }
        }

        for (var i = 0; i < matching.Count; i++)
        {
            if (i >= Parts.Count || Parts[i].Id != matching[i].Id)
            {
                Parts.Insert(i, matching[i]);
            }
        }

        if (SelectedPart is { } selected && !ids.Contains(selected.Id))
        {
            SelectedPart = null;
        }
    }

    private static string Describe(Part part, LocalPinRef pin) =>
        PartPins.FindPinDef(part, pin)?.Name is { Length: > 0 } name ? $"{pin}  ({name})" : pin.ToString();

    /// <summary>
    /// The same pin, then the same pin id on any port, then the same pin name; each new pin is taken once. A rule runs over
    /// every old pin before the next, so a weaker match never takes the pin another old pin matches better.
    /// </summary>
    private Dictionary<LocalPinRef, LocalPinRef> Match(List<LocalPinRef> oldPins, Part part)
    {
        var matches = new Dictionary<LocalPinRef, LocalPinRef>();
        var taken = new HashSet<LocalPinRef>();
        foreach (var rule in new Func<LocalPinRef, LocalPinRef, bool>[]
                 {
                     (old, p) => p == old,
                     (old, p) => p.Pin == old.Pin,
                     (old, p) => PartPins.FindPinDef(_oldPart, old)?.Name is { Length: > 0 } name && PartPins.FindPinDef(part, p)?.Name == name,
                 })
        {
            foreach (var old in oldPins.Where(o => !matches.ContainsKey(o)))
            {
                foreach (var pin in _newPins.Where(p => !taken.Contains(p) && rule(old, p)).Take(1))
                {
                    taken.Add(pin);
                    matches[old] = pin;
                }
            }
        }

        return matches;
    }
}
