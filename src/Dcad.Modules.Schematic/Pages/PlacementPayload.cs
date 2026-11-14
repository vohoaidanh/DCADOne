// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>What a drag onto a page carries (SY-18, SY-19, MD-02): a device, optionally one role piece of it, a part or a
/// symbol. At most one of <see cref="Device"/>, <see cref="Part"/> and <see cref="Symbol"/> is set.</summary>
public sealed record PlacementPayload(DeviceId? Device = null, string? Role = null, PartId? Part = null, SymbolRef? Symbol = null)
{
    public static PlacementPayload None { get; } = new();

    public bool IsEmpty => Device is null && Part is null && Symbol is null;
}
