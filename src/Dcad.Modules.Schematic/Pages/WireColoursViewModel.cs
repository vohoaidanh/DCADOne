// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One colour entry in the wire colours dialog (PR-05).</summary>
public sealed partial class WireColourRow : ObservableObject
{
    [ObservableProperty]
    private string _code;

    [ObservableProperty]
    private string _hexColor;

    [ObservableProperty]
    private string _name;

    public uint Rgb { get; }

    public WireColourRow(string code, uint rgb, string name)
    {
        _code = code;
        Rgb = rgb;
        _hexColor = $"#{rgb & 0xFFFFFF:X6}";
        _name = name;
    }
}

/// <summary>
/// View model for the Wire colours editor dialog (PR-05, SR-DEV-14).
/// Allows managing project wire color codes, swatches, and applying standard presets.
/// </summary>
public sealed partial class WireColoursViewModel : ObservableObject
{
    private readonly DocumentStore _store;

    [ObservableProperty]
    private WireColourRow? _selectedColour;

    [ObservableProperty]
    private string _newCode = string.Empty;

    [ObservableProperty]
    private string _newHex = "#000000";

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    public ObservableCollection<WireColourRow> Colours { get; } = [];

    public IReadOnlyList<string> Presets { get; } = [ColorPresets.Iec60757Name, ColorPresets.JisName, ColorPresets.SaeWordsName];

    [ObservableProperty]
    private string _selectedPreset = ColorPresets.Iec60757Name;

    public WireColoursViewModel(DocumentStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        LoadColours();
    }

    private void LoadColours()
    {
        Colours.Clear();
        foreach (var color in _store.Current.ColorTable.Values.OrderBy(c => c.Code, StringComparer.OrdinalIgnoreCase))
        {
            var name = color.Names.TryGetValue("en", out var n) ? n : color.Code;
            Colours.Add(new WireColourRow(color.Code, color.Rgb, name));
        }
    }

    [RelayCommand]
    private void ApplyPreset()
    {
        ErrorMessage = null;
        if (ColorPresets.Find(SelectedPreset) is null)
        {
            ErrorMessage = SchematicStrings.Format(SchematicStrings.ErrPresetMissing, SelectedPreset);
            return;
        }

        var result = _store.Execute(new ApplyColorPreset(SelectedPreset, ReplaceExisting: true));
        if (!result.Succeeded)
        {
            ErrorMessage = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        LoadColours();
    }

    [RelayCommand]
    private void Add()
    {
        ErrorMessage = null;
        var code = NewCode.Trim().ToUpperInvariant();
        var name = NewName.Trim();
        var hex = NewHex.Trim();

        if (string.IsNullOrWhiteSpace(code))
        {
            ErrorMessage = SchematicStrings.ErrColourCodeEmpty;
            return;
        }

        if (hex.StartsWith('#'))
        {
            hex = hex[1..];
        }

        if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            ErrorMessage = SchematicStrings.ErrColourHex;
            return;
        }

        var def = new ColorDefinition(code, rgb)
        {
            Names = ValueDictionary<string, string>.Empty.Add("en", name),
        };

        var result = _store.Execute(new SetColor(def));
        if (!result.Succeeded)
        {
            ErrorMessage = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        LoadColours();
        NewCode = string.Empty;
        NewName = string.Empty;
        NewHex = "#000000";
    }

    [RelayCommand]
    private void Remove(WireColourRow? row)
    {
        ErrorMessage = null;
        var target = row ?? SelectedColour;
        if (target is null)
        {
            return;
        }

        var result = _store.Execute(new RemoveColor(target.Code));
        if (!result.Succeeded)
        {
            ErrorMessage = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        Colours.Remove(target);
    }
}
