// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Canvas.Tools;
using Dcad.Core;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>SC-TOOL-02: the Tool tab while a symbol is in hand, in step with the keys that change it.</summary>
public sealed partial class PlaceToolOptionsViewModel : ObservableObject
{
    private static readonly string[] RotationChoices = ["0°", "90°", "180°", "270°"]; // by Rotation's value

    private readonly SheetEditorViewModel _editor;
    private readonly PlaceSymbolTool _tool;
    private readonly Func<string> _readDevice;

    [ObservableProperty]
    private string _device;

    [ObservableProperty]
    private string? _selectedVariant;

    [ObservableProperty]
    private string _selectedRotation;

    public PlaceToolOptionsViewModel(SheetEditorViewModel editor, PlaceSymbolTool tool, Func<string> device, bool repeats)
    {
        _editor = editor;
        _tool = tool;
        _readDevice = device;
        _device = device();
        RepeatPlacement = repeats ? SchematicStrings.ToolOptionOn : SchematicStrings.ToolOptionOff;
        _selectedVariant = tool.Variant;
        _selectedRotation = Label(tool.Rotation);
        tool.Changed += (_, _) =>
        {
            SelectedVariant = tool.Variant;
            SelectedRotation = Label(tool.Rotation);
        };
    }

    public string RepeatPlacement { get; }

    /// <summary>The value, device and kit rows of a library symbol in hand (SC-TOOL-04); null for a device or a part.</summary>
    public PlaceSymbolOptionsViewModel? Symbol { get; init; }

    public bool HasSymbol => Symbol is not null;

    /// <summary>The Device line names the device; the symbol's own Device combo replaces it when there is a choice.</summary>
    public bool ShowDeviceText => Symbol is not { HasDeviceChoices: true };

    public IReadOnlyList<string> Variants => _tool.Variants;

    public bool HasVariants => _tool.Variants.Count > 1;

    public IReadOnlyList<string> Rotations { get; } = RotationChoices;

    /// <summary>A new device's next free tag, or the device's own, follows the document.</summary>
    public void RefreshDevice() => Device = _readDevice();

    public void ReturnKeysToPage() => _editor.ClaimPlacementKeys();

    partial void OnSelectedVariantChanged(string? value)
    {
        if (value is not null && value != _tool.Variant)
        {
            _editor.PlacementSetVariant(value);
        }
    }

    partial void OnSelectedRotationChanged(string value)
    {
        var index = Array.IndexOf(RotationChoices, value);
        if (index >= 0 && (Rotation)index != _tool.Rotation)
        {
            _editor.PlacementSetRotation((Rotation)index);
        }
    }

    private static string Label(Rotation rotation) => RotationChoices[(int)rotation];
}
