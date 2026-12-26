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
/// MD-10: where a placed piece of the device goes on the new part: one of its roles, a new device of the old part
/// (split), or nowhere (the symbol is deleted).
/// </summary>
public sealed partial class RoleMapRow(string oldRole, string label, IReadOnlyList<string> choices, Action changed) : ObservableObject
{
    [ObservableProperty]
    private string? _selectedNew = string.Empty;

    public string OldRole { get; } = oldRole;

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
    private readonly IReadOnlyList<FunctionPlacement> _pieces;
    private readonly Dictionary<PartId, bool> _compatible = [];
    private List<LocalPinRef> _newPins = [];
    private IReadOnlyList<WireId> _dropped = [];
    private bool _matching;
    private HashSet<LocalPinRef> _leaving = [];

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
        if (!DeviceParts.TryBody(store.Current, store.Context.Parts, _device, out var oldPart))
        {
            throw new ArgumentException($"Device '{_device.Tag}' has an unknown part.", nameof(deviceId));
        }

        _oldPart = oldPart;
        _pieces = FunctionPlacements.Of(store.Current, store.Context.Parts, deviceId);
        _all = offered.Where(p => !DeviceParts.Uses(_device, p.Id)).ToList();
        Filter();
    }

    /// <summary>The device's tag and part, for the title line; with the part chosen in DL-10, old → new.</summary>
    public string DeviceLabel => !ShowsList && SelectedPart is { } part
        ? $"{_device.Tag}  ·  {DeviceParts.MainText(_device)}  →  {part.Id}"
        : $"{_device.Tag}  ·  {DeviceParts.MainText(_device)}";

    /// <summary>
    /// LB-11: false when the part was chosen in the Part selection dialog (DL-10) - the dialog then only pairs the pieces
    /// and pins, and offers to choose another part. True keeps the dialog's own list (tests drive it that way).
    /// </summary>
    public bool ShowsList { get; init; } = true;

    /// <summary>The map column of the dialog: beside the list, or across both columns without it.</summary>
    public int MapColumn => ShowsList ? 1 : 0;

    public int MapSpan => ShowsList ? 1 : 2;

    /// <summary>CR-55: the device had no part, and every drawn piece and wired pin has its place on the new one - nothing to ask.</summary>
    public bool IsPlain => DeviceParts.LacksPart(_device) && SelectedPart is not null && !HasDroppedWires
        && RoleRows.All(r => r.SelectedNew is { } role && role != SplitChoice && role != DeleteChoice)
        && RoleRows.Select(r => r.SelectedNew).Distinct(StringComparer.Ordinal).Count() == RoleRows.Count;

    /// <summary>The user asked to go back to the Part selection dialog.</summary>
    public bool WantsAnotherPart { get; private set; }

    /// <summary>Raised when the user asks to choose another part; the dialog closes.</summary>
    public event EventHandler? AnotherPartRequested;

    [RelayCommand]
    private void ChooseAnother()
    {
        WantsAnotherPart = true;
        AnotherPartRequested?.Invoke(this, EventArgs.Empty);
    }

    public ObservableCollection<Part> Parts { get; } = [];

    public ObservableCollection<PinMapRow> Rows { get; } = [];

    /// <summary>MD-10: one row per placed piece of the device (role), above the pin rows.</summary>
    public ObservableCollection<RoleMapRow> RoleRows { get; } = [];

    public bool HasRoleRows => RoleRows.Count > 0;

    /// <summary>What a role row offers for "move it to a new device of the old part".</summary>
    public static string SplitChoice => SchematicStrings.ChangePartSplit;

    /// <summary>What a role row offers for "delete its symbols".</summary>
    public static string DeleteChoice => SchematicStrings.ChangePartDeleteSymbol;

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
    public bool IsCompatible(Part part)
    {
        if (!_compatible.TryGetValue(part.Id, out var compatible))
        {
            compatible = PartAssignment.Fits(_store.Current, _store.Context.Parts, _device, _oldPart, _pieces, part); // one rule for Change part and Assign part
            _compatible[part.Id] = compatible;
        }

        return compatible;
    }

    partial void OnSelectedPartChanged(Part? value)
    {
        WantsAnotherPart = false;
        OnPropertyChanged(nameof(DeviceLabel));
        ApplyCommand.NotifyCanExecuteChanged();
        Rows.Clear();
        ConfirmDrop = false;
        if (value is null)
        {
            _newPins = [];
            UpdateDropped();
            return;
        }

        _newPins = [.. DevicePins.Of(_device, value)];
        var suggestion = PartMatch.Suggest(_store.Current, _store.Context.Parts, _device.Id, value);
        var newRoles = PartFunctions.Of(_store.Current, _store.Context.Parts, value).Select(m => m.Id).Distinct(StringComparer.Ordinal).ToList();
        var roleChoices = newRoles.Append(SplitChoice).Append(DeleteChoice).ToList();
        _matching = true;
        RoleRows.Clear();
        foreach (var piece in _pieces.Where(p => p.Role is not null && !p.IsFree))
        {
            var where = string.Join(", ", piece.Placements.Select(p => p.Location.ToString()));
            var row = new RoleMapRow(piece.Role!, $"{piece.Role}  {piece.PinText}  ({where})", roleChoices, RebuildPins);
            row.SelectedNew = suggestion.RoleMap.TryGetValue(piece.Role!, out var role) ? role : SplitChoice;
            RoleRows.Add(row);
        }

        OnPropertyChanged(nameof(HasRoleRows));
        _matching = false;
        RebuildPins();
    }

    /// <summary>The pin rows, paired by function for the role choices made (MD-10); pins of a split role leave with it.</summary>
    private void RebuildPins()
    {
        if (_matching || SelectedPart is not { } part)
        {
            return;
        }

        var forced = RoleRows.ToDictionary(r => r.OldRole, r => r.SelectedNew is { } c && c != SplitChoice && c != DeleteChoice ? c : null, StringComparer.Ordinal);
        var deleted = RoleRows.Where(r => r.SelectedNew == DeleteChoice).Select(r => r.OldRole).ToHashSet(StringComparer.Ordinal);
        var suggestion = PartMatch.Suggest(_store.Current, _store.Context.Parts, _device.Id, part, forced, deleted);
        _leaving = RoleRows.Where(r => r.SelectedNew == SplitChoice)
            .SelectMany(r => _pieces.First(p => p.Role == r.OldRole).Pins)
            .ToHashSet();
        var choices = _newPins.Select(p => p.ToString()).Prepend(NoPin).ToList();
        _matching = true;
        Rows.Clear();
        foreach (var old in DevicePins.Of(_device, _oldPart).Where(p => !_leaving.Contains(p)))
        {
            var row = new PinMapRow(old, Describe(_oldPart, old), choices, UpdateDropped);
            row.SelectedNew = suggestion.PinMap.TryGetValue(old, out var pin) ? pin.ToString() : NoPin;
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

        var tags = _store.Current.Devices.Values.Select(d => d.Tag).ToList();
        var split = new List<KeyValuePair<string, Device>>();
        foreach (var row in RoleRows.Where(r => r.SelectedNew == SplitChoice))
        {
            var tag = DeviceTagSuggester.Suggest(_store.Context.Parts, _oldPart, tags);
            tags.Add(tag);
            split.Add(new(row.OldRole, DeviceParts.NewLike(_device, DeviceId.New(), tag) with { ParentId = null }));
        }

        var command = new ChangeDevicePart(_device.Id, part.Id, PinMap(), ConfirmDrop)
        {
            RoleMap = ValueDictionary.Create(RoleRows
                .Where(r => r.SelectedNew is { } c && c != SplitChoice && c != DeleteChoice)
                .Select(r => new KeyValuePair<string, string>(r.OldRole, r.SelectedNew!))),
            Split = ValueDictionary.Create(split),
            RemoveRoles = ValueList.From(RoleRows.Where(r => r.SelectedNew == DeleteChoice).Select(r => r.OldRole)),
        };
        var result = _store.Execute(command);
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
        // Wires on the pins of a split role move with it, so they are not dropped.
        var wires = SelectedPart is null
            ? []
            : ChangeDevicePart.WiresOnDroppedPins(document, _device.Id, map).Where(id => DropsBesidesLeaving(document.Wires[id], map)).ToList();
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

    /// <summary>Whether a wire has an end on a pin of this device that neither stays (mapped) nor leaves with a split.</summary>
    private bool DropsBesidesLeaving(Wire wire, ValueDictionary<LocalPinRef, LocalPinRef> map)
    {
        bool Dropped(PinRef pin) => pin.Device == _device.Id && !_leaving.Contains(pin.Local) && !map.ContainsKey(pin.Local);
        return Dropped(wire.A) || Dropped(wire.B);
    }
}
