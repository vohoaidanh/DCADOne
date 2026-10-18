// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Engine.CrossReferences;

/// <summary>A location on a sheet: its number and zone (column number + row letter, docs/06 section 3).</summary>
public readonly record struct SheetZone(int SheetNumber, string Zone)
{
    public override string ToString() => $"{SheetNumber}.{Zone}";
}
