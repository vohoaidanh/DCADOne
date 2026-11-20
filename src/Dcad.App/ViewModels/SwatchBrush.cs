// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;

namespace Dcad.App.ViewModels;

/// <summary>S9: the brush of a palette colour (0xRRGGBB), for the ribbon's and the Properties' colour swatches.</summary>
internal static class SwatchBrush
{
    public static IBrush? Of(uint? rgb) =>
        rgb is { } value ? new SolidColorBrush(Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value)) : null;
}

/// <summary>One colour of a Properties field's palette: a click writes its value, as typing it would.</summary>
public sealed record SwatchViewModel(string Value, string Label, IBrush Brush, IRelayCommand Choose);
