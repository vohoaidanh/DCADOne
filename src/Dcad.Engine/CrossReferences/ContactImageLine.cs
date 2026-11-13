// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Engine.CrossReferences;

/// <summary>One line of the contact image under a relay coil (SY-16): <c>30-87 → 2.4C</c>.</summary>
/// <summary>
/// One line of the contact image under a relay coil (SY-16, MD-04): the contact's pins, where it is drawn, and its kind.
/// A spare contact (in the part, drawn nowhere) has no location and reads <c>21-22 —</c>.
/// </summary>
public sealed record ContactImageLine(string Pins, SheetZone? Location, Devices.FunctionKind Kind = Devices.FunctionKind.Other)
{
    public bool IsSpare => Location is null;

    public override string ToString() => Location is { } at ? $"{Pins} → {at}" : $"{Pins} —";
}
