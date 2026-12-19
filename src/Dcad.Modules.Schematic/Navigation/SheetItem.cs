// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>A sheet in the project tree.</summary>
public sealed record SheetItem(SheetId Id, int Number, string? Title)
{
    public string Label => string.IsNullOrWhiteSpace(Title) ? $"{Number}" : $"{Number}  {Title}";

    public override string ToString() => Label;
}
