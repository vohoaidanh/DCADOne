// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>The Device combo of the Tool tab: a new device, or an existing one that still lacks a symbol this one draws (SF-06).</summary>
public sealed record DeviceChoice(DeviceId? Device, string Role, string Label)
{
    public bool IsNew => Device is null;

    public override string ToString() => Label;
}

/// <summary>SC-TOOL-04: what the Tool tab adds while a library symbol is in hand - the value, the device, the kit.</summary>
public sealed partial class PlaceSymbolOptionsViewModel : ObservableObject
{
    private readonly Func<string, string?> _setValue;
    private readonly Action<DeviceChoice> _choose;
    private readonly Action _returnKeys;
    private readonly SymbolDefaults _defaults;
    private string _applied;

    [ObservableProperty]
    private string _valueText;

    [ObservableProperty]
    private string? _valueError;

    [ObservableProperty]
    private DeviceChoice _selectedDevice;

    [ObservableProperty]
    private bool _placeRemaining;

    public PlaceSymbolOptionsViewModel(
        SymbolDefaults defaults,
        bool takesValue,
        string? unit,
        IReadOnlyList<string> presets,
        string value,
        IReadOnlyList<DeviceChoice> choices,
        DeviceChoice selected,
        bool hasKit,
        Func<string, string?> setValue,
        Action<DeviceChoice> choose,
        Action returnKeys)
    {
        _defaults = defaults;
        TakesValue = takesValue;
        Unit = unit ?? string.Empty;
        Presets = presets;
        _valueText = value;
        _applied = value;
        DeviceChoices = choices;
        _selectedDevice = selected;
        HasKit = hasKit;
        _placeRemaining = defaults.PlaceRemaining;
        _setValue = setValue;
        _choose = choose;
        _returnKeys = returnKeys;
    }

    /// <summary>The template asks for a value.</summary>
    public bool TakesValue { get; }

    /// <summary>The value row shows for a new device only: an existing device keeps the part it has.</summary>
    public bool HasValue => TakesValue && SelectedDevice.IsNew;

    public string Unit { get; }

    public IReadOnlyList<string> Presets { get; }

    public IReadOnlyList<DeviceChoice> DeviceChoices { get; }

    /// <summary>There is an existing device to choose; otherwise the Tool tab only names the new one.</summary>
    public bool HasDeviceChoices => DeviceChoices.Count > 1;

    /// <summary>The part has more than one symbol (a relay's coil and contact): the follow-on choice makes sense.</summary>
    public bool HasKit { get; }

    /// <summary>V on the page: the value box takes the focus with its text selected.</summary>
    public event EventHandler? FocusValueRequested;

    public void RequestFocusValue() => FocusValueRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Enter or Tab in the value box, or a preset picked: the value is applied, or the error is shown and nothing changes.</summary>
    public void CommitValue()
    {
        if (ValueText == _applied)
        {
            ValueError = null;
            return;
        }

        ValueError = _setValue(ValueText);
        if (ValueError is null)
        {
            _applied = ValueText.Trim();
        }

        _returnKeys();
    }

    /// <summary>Esc in the value box: the text goes back to what is applied.</summary>
    public void RestoreValue()
    {
        ValueText = _applied;
        ValueError = null;
        _returnKeys();
    }

    public void ReturnKeysToPage() => _returnKeys();

    partial void OnSelectedDeviceChanged(DeviceChoice value)
    {
        OnPropertyChanged(nameof(HasValue));
        _choose(value);
    }

    partial void OnPlaceRemainingChanged(bool value) => _defaults.PlaceRemaining = value;
}
