// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>CR-55: one thing the next wires can be, a button of its own: a size, a colour, or both as the drawing has them.</summary>
public sealed record WireChoice(string Text, IBrush? Swatch, bool IsChosen, ICommand Take)
{
    public bool HasSwatch => Swatch is not null;

    public string? Tip { get; init; }

    /// <summary>The brush of a colour's RGB (0xRRGGBB).</summary>
    internal static IBrush BrushOf(uint rgb) => new ImmutableSolidColorBrush(Color.FromUInt32(0xFF000000 | rgb));
}
