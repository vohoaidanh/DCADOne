// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;

namespace Dcad.App.Ribbon;

/// <summary>One option of a <see cref="RibbonAction.Choice"/> combo (e.g. Theme ▸ Dark); <see cref="Swatch"/> is the colour
/// it stands for (a wire colour, S9), drawn beside it, or null.</summary>
public sealed record RibbonChoice(string Label, ICommand Run)
{
    public Avalonia.Media.IBrush? Swatch { get; init; }

    public bool HasSwatch => Swatch is not null;
}
