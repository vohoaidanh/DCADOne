// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// What symbol-first placing remembers between symbols, shared by the pages of one host (like <see cref="WireDefaults"/>):
/// the last value placed for each template and whether the other symbols of a device follow its first (SF-04, SF-06).
/// Kept for the session; the module has no settings channel yet, so neither survives a restart.
/// </summary>
public sealed class SymbolDefaults
{
    /// <summary>The last value placed for a template in this session, by template id.</summary>
    public Dictionary<PartId, string> LastValues { get; } = [];

    /// <summary>"Then place remaining symbols": after a device's first symbol the next role not placed is in hand (SF-06).</summary>
    public bool PlaceRemaining { get; set; } = true;
}
