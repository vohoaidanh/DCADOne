// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// What symbol-first placing remembers between symbols, shared by the pages of one host (like <see cref="WireDefaults"/>):
/// the last value placed for each block and whether the other symbols of a device follow its first (SF-04, SF-06).
/// The values are kept for the session; *Then place remaining symbols* is a setting (ST-07).
/// </summary>
public sealed class SymbolDefaults
{
    /// <summary>The last value placed for a block in this session (a device with no part, ADR 0023 §3), by block id.</summary>
    public Dictionary<FunctionTypeId, string> LastValues { get; } = [];

    private bool _placeRemaining = true;

    /// <summary>Where <see cref="PlaceRemaining"/> is kept (ST-07); null = for this session only.</summary>
    public Settings.SchematicSettings? Settings { get; init; }

    /// <summary>"Then place remaining symbols": after a device's first symbol the next role not placed is in hand (SF-06).</summary>
    public bool PlaceRemaining
    {
        get => Settings?.PlaceRemainingSymbols ?? _placeRemaining;
        set
        {
            _placeRemaining = value;
            if (Settings is { } settings)
            {
                settings.PlaceRemainingSymbols = value;
            }
        }
    }
}
