// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.ComponentModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.App.ViewModels;

/// <summary>
/// The NEWDEVICE dialog (M5-T6, docs/07-ui-ux.md section 4: "tag, part, location -> creates device
/// (not placed)"). Pick a part (or a temporary generic part), accept or edit the suggested tag, then
/// <see cref="CreateCommand"/> runs <see cref="AddDevice"/>, which creates a harness connector for every
/// port of the part and embeds a library part into the project (one undo step).
/// </summary>
public sealed partial class NewDeviceViewModel : ObservableObject
{
    public const int MaxPinCount = 999;

    private readonly DocumentStore _store;
    private bool _suggestingTag;
    private bool _tagEditedByUser;

    [ObservableProperty]
    private string _tag = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private LocationOption? _selectedLocation;

    [ObservableProperty]
    private decimal? _pinCount;

    [ObservableProperty]
    private bool _needsPinCount;

    [ObservableProperty]
    private string? _error;

    public NewDeviceViewModel(DocumentStore store, IEnumerable<Part> libraryParts)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        Picker = new PartPickerViewModel(store.Current.LocalParts.Values, libraryParts);
        Picker.PropertyChanged += OnPickerPropertyChanged;
        Locations =
        [
            new LocationOption(null, Strings.NewDeviceLocationNone),
            .. store.Current.Locations.Values.OrderBy(l => l.Name, StringComparer.CurrentCulture).Select(l => new LocationOption(l.Code, $"{l.Name} ({l.Code})")),
        ];
        SelectedLocation = Locations[0];
    }

    /// <summary>Raised after the device was created; the dialog closes on it.</summary>
    public event EventHandler? Created;

    public PartPickerViewModel Picker { get; }

    public IReadOnlyList<LocationOption> Locations { get; }

    public DeviceId? CreatedDeviceId { get; private set; }

    [RelayCommand]
    private void UseTemporaryTwoPinPart() => Picker.Select(BuiltInParts.Generic2Pin);

    [RelayCommand]
    private void UseTemporaryDevice() => Picker.Select(BuiltInParts.GenericDevice);

    private bool CanCreate() => Picker.SelectedPart is not null && !string.IsNullOrWhiteSpace(Tag) && InputError() is null;

    /// <summary>What is wrong with the typed values (docs/ui SH-20: shown inline while typing, and Create stays disabled):
    /// a tag already used, or a pin count out of range; null when they are fine.</summary>
    private string? InputError()
    {
        var tag = Tag.Trim();
        // Same rule as DocumentValidator's DEVICE_TAG_DUPLICATE (trimmed, case-insensitive), checked here to give a
        // clearer message than the generic invariant error, and before Create rather than after.
        if (tag.Length > 0 && _store.Current.Devices.Values.Any(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase)))
        {
            return string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.NewDeviceTagTaken), tag);
        }

        return NeedsPinCount && (PinCount is not { } count || count < 0 || count > MaxPinCount || count != decimal.Truncate(count))
            ? string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.NewDevicePinCountInvalid), MaxPinCount)
            : null;
    }

    /// <summary>Shows the typed values' problem at once and enables Create only when there is none.</summary>
    private void Validate()
    {
        Error = InputError();
        CreateCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private void Create()
    {
        if (Picker.SelectedPart is not { } choice)
        {
            return;
        }

        if (InputError() is { } invalid)
        {
            Error = invalid; // Create is disabled meanwhile; a direct call is refused the same way
            return;
        }

        var tag = Tag.Trim();
        var pins = NeedsPinCount && PinCount is { } count ? (int)count : 0;

        var device = new Device
        {
            Id = DeviceId.New(),
            Tag = tag,
            PartId = choice.Part.Id,
            Description = Description.Trim(),
            Location = SelectedLocation?.Code,
            DynamicPinCount = pins,
        };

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

        Validate();
    }

    partial void OnPinCountChanged(decimal? value) => Validate();

    private void OnPickerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PartPickerViewModel.SelectedPart))
        {
            return;
        }

        var choice = Picker.SelectedPart;
        NeedsPinCount = choice?.HasDynamicPins == true;
        PinCount = choice?.Part.Category == PartCategory.Generic ? 2 : 0;
        if (choice is not null && !_tagEditedByUser)
        {
            _suggestingTag = true;
            try
            {
                Tag = DeviceTagSuggester.Suggest(choice.Part.Category, _store.Current.Devices.Values.Select(d => d.Tag));
            }
            finally
            {
                _suggestingTag = false;
            }
        }

        Validate();
    }
}
