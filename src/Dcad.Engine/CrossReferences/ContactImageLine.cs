// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Engine.CrossReferences;

/// <summary>One line of the contact image under a relay coil (SY-16): <c>30-87 → 2.4C</c>.</summary>
public sealed record ContactImageLine(string Pins, SheetZone Location)
{
    public override string ToString() => $"{Pins} → {Location}";
}
