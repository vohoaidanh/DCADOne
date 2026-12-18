// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>An entry of the project's location pick-list; <see cref="Code"/> null means "no location".</summary>
public sealed record LocationOption(string? Code, string Label)
{
    public override string ToString() => Label;
}

/// <summary>P8: a function block a device with no part may be made of, by its name in the UI language.</summary>
public sealed record FunctionChoice(FunctionDefinition Block, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// The New device dialog (M5-T6, D-74: the Schematic module's): a part - chosen in the Part selection dialog (DL-10) -
/// or none (a temporary device: no part and one black-box function of two or a chosen number of points, ADR 0023 §3), then
/// the suggested tag (kept once the user types one), location and description. <see cref="CreateCommand"/> runs one
/// <see cref="AddDevice"/>, which creates a harness connector for every port of the part and embeds a library part (one
/// undo step).
/// </summary>
public sealed partial class NewDeviceViewModel : ObservableObject
{
    public const int MaxPinCount = 999;

    private readonly DocumentStore _store;
    private bool _suggestingTag;
    private bool _tagEditedByUser;
    private bool _settingPinCount;
    private bool _pinCountEditedByUser;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PartLabel), nameof(HasPart))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private Part? _part;

    /// <summary>A device with no part, drawn as a box of <see cref="PinCount"/> points until a part is assigned.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PartLabel))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private bool _isTemporary;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _tag = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private LocationOption? _selectedLocation;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private decimal? _pinCount;

    [ObservableProperty]
    private bool _needsPinCount;

    [ObservableProperty]
    private string? _error;

    /// <summary>P8 (ADR 0023 §3): the function a device with no part is made of; null while a part is chosen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasValueField), nameof(ValueLabel), nameof(HasNoPart), nameof(PartLabel))]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private FunctionChoice? _selectedFunction;

    /// <summary>The value of the function's first number field (a fuse's "20"), read through its quantity.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _valueText = string.Empty;

    /// <param name="store">The open project.</param>
    /// <param name="location">CR-23: the location the last new device took, offered again (the project still has it).</param>
    public NewDeviceViewModel(DocumentStore store, string? location = null)
    {
        FunctionChoices = [.. store.Context.Parts.FunctionTypes.Concat(FunctionTypes.BuiltIn).DistinctBy(b => b.Id)
            .Where(b => b.Io is null)
            .Select(b => new FunctionChoice(b, b.NameIn(Language)))
            .OrderBy(c => c.Label, StringComparer.CurrentCultureIgnoreCase)];
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        Locations =
        [
            new LocationOption(null, SchematicStrings.NewDeviceLocationNone),
            .. store.Current.Locations.Values.OrderBy(l => l.Name, StringComparer.CurrentCulture).Select(l => new LocationOption(l.Code, $"{l.Name} ({l.Code})")),
        ];
        SelectedLocation = Locations.FirstOrDefault(l => l.Code is not null && l.Code == location) ?? Locations[0];
    }

    /// <summary>Raised after the device was created; the dialog closes on it.</summary>
    public event EventHandler? Created;

    /// <summary>Raised when the user asks to choose the part in the Part selection dialog; the dialog closes on it.</summary>
    public event EventHandler? PartRequested;

    public IReadOnlyList<LocationOption> Locations { get; }

    public DeviceId? CreatedDeviceId { get; private set; }

    /// <summary>The user asked for the Part selection dialog (the dialog closed for it, the values are kept).</summary>
    public bool WantsPart { get; private set; }

    public bool HasPart => Part is not null;

    /// <summary>P8: the blocks a device with no part may be made of - every block but an ECU channel's, by name.</summary>
    public IReadOnlyList<FunctionChoice> FunctionChoices { get; }

    public bool HasNoPart => SelectedFunction is not null;

    public bool HasValueField => ValueField is not null;

    /// <summary>The value field's name and unit ("Rating (A)").</summary>
    public string ValueLabel => ValueField is { } valueField
        ? valueField.UnitLabel() is { } unit ? $"{valueField.NameIn(Language)} ({unit})" : valueField.NameIn(Language)
        : string.Empty;

    private static string Language => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    private AttributeDef? ValueField => SelectedFunction is { } choice
        ? DeviceProperties.ValueField(_store.Current, _store.Context.Parts, choice.Block.Id)
        : null;

    public string PartLabel => Part is { } part
        ? string.IsNullOrWhiteSpace(part.Description) ? part.Id.Value : $"{part.Id}  ·  {part.Description}"
        : IsTemporary ? SchematicStrings.Format(SchematicStrings.NewDeviceMadeOf, SelectedFunction?.Label ?? string.Empty)
        : SchematicStrings.NewDeviceNoPart;

    /// <summary>Takes the part with this id (the project's or a library's); false if there is none.</summary>
    public bool Select(PartId id)
    {
        if (!PartResolver.TryResolve(_store.Current, _store.Context.Parts, id, out var part))
        {
            return false;
        }

        Part = part;
        return true;
    }

    /// <summary>The Part selection dialog was answered (a part, the same part, or Cancel): the dialog shows again and
    /// closes normally after that.</summary>
    public void PartRequestAnswered() => WantsPart = false;

    [RelayCommand]
    private void ChoosePart()
    {
        WantsPart = true;
        PartRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void UseTemporaryTwoPinPart() => UseTemporary(countChosen: false);

    [RelayCommand]
    private void UseTemporaryDevice() => UseTemporary(countChosen: true);

    private void UseTemporary(bool countChosen)
    {
        Part = null;
        SelectedFunction = FunctionChoices.FirstOrDefault(c => c.Block.Id == FunctionTypes.BlackBox);
        NeedsPinCount = countChosen;
        if (!countChosen || !_pinCountEditedByUser)
        {
            _settingPinCount = true;
            try
            {
                PinCount = 2;
                _pinCountEditedByUser = false;
            }
            finally
            {
                _settingPinCount = false;
            }
        }

        IsTemporary = true;
        SuggestTag(DeviceTagSuggester.Suggest(_store.Context.Parts, ProductGroupId.Generic, _store.Current.Devices.Values.Select(d => d.Tag)));
        Error = InputError();
    }

    private bool CanCreate() => (Part is not null || IsTemporary) && !string.IsNullOrWhiteSpace(Tag) && InputError() is null;

    /// <summary>What is wrong with the typed values (docs/ui SH-20: shown inline while typing, and Create stays disabled):
    /// a tag already used, or a pin count out of range; null when they are fine.</summary>
    private string? InputError()
    {
        var tag = Tag.Trim();
        // Same rule as DocumentValidator's DEVICE_TAG_DUPLICATE (trimmed, case-insensitive), checked here to give a
        // clearer message than the generic invariant error, and before Create rather than after.
        if (tag.Length > 0 && _store.Current.Devices.Values.Any(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase)))
        {
            return SchematicStrings.Format(SchematicStrings.NewDeviceTagTaken, tag);
        }

        if (ValueField is { } valueField && ValueText.Trim().Length > 0 && !DeviceProperties.TryRead(valueField, ValueText, out _, out var valueError))
        {
            return valueError;
        }

        return NeedsPinCount && (PinCount is not { } count || count < 1 || count > MaxPinCount || count != decimal.Truncate(count))
            ? SchematicStrings.Format(SchematicStrings.NewDevicePinCountInvalid, MaxPinCount)
            : null;
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private void Create()
    {
        if (Part is null && !IsTemporary)
        {
            return;
        }

        if (InputError() is { } invalid)
        {
            Error = invalid; // Create is disabled meanwhile; a direct call is refused the same way
            return;
        }

        var device = new Device
        {
            Id = DeviceId.New(),
            Tag = Tag.Trim(),
            Parts = Part is { } part ? DeviceParts.Only(part.Id) : [],
            Description = Description.Trim(),
            Location = SelectedLocation?.Code,
        };
        if (Part is null)
        {
            device = NoPart(device, SelectedFunction?.Block, PinCount is { } count ? (int)count : 2);
        }

        var result = _store.Execute(new AddDevice(device));
        if (!result.Succeeded)
        {
            Error = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        Error = null;
        CreatedDeviceId = device.Id;
        Created?.Invoke(this, EventArgs.Empty);
    }

    partial void OnTagChanged(string value)
    {
        if (!_suggestingTag)
        {
            // A cleared tag hands control back to the suggestion; any other edit is the user's choice.
            _tagEditedByUser = !string.IsNullOrWhiteSpace(value);
        }

        Error = InputError();
    }

    partial void OnValueTextChanged(string value) => Error = InputError();

    partial void OnSelectedFunctionChanged(FunctionChoice? value)
    {
        if (value is null)
        {
            return;
        }

        var block = value.Block;
        Part = null;
        IsTemporary = true;
        NeedsPinCount = block.IsDynamic || block.Id == FunctionTypes.InlineConnector;
        var group = ConnectionDevices.IsConnection(block.Id)
            ? ConnectionDevices.GroupOf(ConnectionDevices.New(DeviceId.New(), string.Empty, block.Id, 1))
            : ProductGroups.StartingWith(_store.Context.Parts, block.Id) ?? ProductGroupId.Generic;
        SuggestTag(DeviceTagSuggester.Suggest(_store.Context.Parts, group, _store.Current.Devices.Values.Select(d => d.Tag)));
        Error = InputError();
    }

    // P8 (ADR 0023 §3): a device with no part, made of one function of the chosen block - a connection device as Core makes it
    // (a splice of n points, an inline connector of n cavities), a black box of n points, else the block's points on port P
    // with its value.
    private Device NoPart(Device device, FunctionDefinition? block, int count)
    {
        if (block is null || block.Id == FunctionTypes.BlackBox)
        {
            return device with { Functions = Box(count) };
        }

        if (block.Id == FunctionTypes.InlineConnector)
        {
            return ConnectionDevices.Inline(device.Id, device.Tag, count) with { Description = device.Description, Location = device.Location };
        }

        if (ConnectionDevices.IsConnection(block.Id))
        {
            return ConnectionDevices.New(device.Id, device.Tag, block.Id, count) with { Description = device.Description, Location = device.Location };
        }

        var (id, function) = SymbolFirst.Function(device, block, count);
        if (ValueField is { } valueField && ValueText.Trim().Length > 0 && DeviceProperties.TryRead(valueField, ValueText, out var read, out _))
        {
            function = DeviceProperties.WithValue(function, valueField.Key, read);
        }

        return device with { Functions = device.Functions.SetItem(id, function) };
    }

    partial void OnPinCountChanged(decimal? value)
    {
        if (!_settingPinCount)
        {
            _pinCountEditedByUser = true;
        }

        Error = InputError();
    }

    // A temporary device: one black-box function whose points are pins P.1 … P.n.
    private static ValueDictionary<string, DeviceFunction> Box(int points) =>
        ValueDictionary<string, DeviceFunction>.Empty.SetItem("box", new DeviceFunction
        {
            Type = FunctionTypes.BlackBox,
            Points = ValueDictionary.Create(Enumerable.Range(1, points).Select(i =>
            {
                var n = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return new KeyValuePair<string, LocalPinRef>(n, new LocalPinRef("P", n));
            })),
        });

    private void SuggestTag(string tag)
    {
        if (_tagEditedByUser)
        {
            return;
        }

        _suggestingTag = true;
        try
        {
            Tag = tag;
        }
        finally
        {
            _suggestingTag = false;
        }
    }

    partial void OnPartChanged(Part? value)
    {
        WantsPart = false;
        if (value is null)
        {
            return;
        }

        IsTemporary = false;
        NeedsPinCount = false;
        SelectedFunction = null;
        SuggestTag(DeviceTagSuggester.Suggest(_store.Context.Parts, value, _store.Current.Devices.Values.Select(d => d.Tag)));
        Error = InputError();
    }
}
