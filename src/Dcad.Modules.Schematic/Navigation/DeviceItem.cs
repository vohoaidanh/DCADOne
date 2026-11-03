// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>A device in the project tree.</summary>
public sealed record DeviceItem(DeviceId Id, string Label, string StatusGlyph = "", string? StatusDetail = null)
{
    public override string ToString() => Label;
}
