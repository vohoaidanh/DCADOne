// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;

namespace Dcad.Engine.CrossReferences;

/// <summary>
/// Where one symbol instance of a device is shown, and the other locations it should reference
/// (docs/06-harness-engine.md section 3).
/// </summary>
public sealed record DeviceCrossReference
{
    public required SymbolInstanceId SymbolInstance { get; init; }

    public required DeviceId Device { get; init; }

    public required SheetZone Location { get; init; }

    /// <summary>
    /// For a relay-style device (coil/contact internal links, partial symbols): the coil's contacts or the
    /// contact's coil. Otherwise every other symbol instance of the device.
    /// </summary>
    public required ValueList<SheetZone> Others { get; init; }

    /// <summary>On a relay's coil: where each of its contacts is drawn, by pins (SY-16).</summary>
    public ValueList<ContactImageLine> Contacts { get; init; } = [];
}
