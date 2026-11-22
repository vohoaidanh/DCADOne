// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>
/// CR-23, CR-24: what a new project starts with besides the built-in defaults - a company's list of locations, its units and
/// its wire size unit. Kept by the app, not by a project; each member left out keeps the built-in default.
/// </summary>
public sealed record NewProjectDefaults
{
    public static NewProjectDefaults BuiltIn { get; } = new();

    /// <summary>The locations of a new project; null = <see cref="DefaultLocations.All"/>.</summary>
    public ValueList<Location>? Locations { get; init; }

    /// <summary>The unit of each quantity (<see cref="ProjectSettings.Units"/>); null = none chosen.</summary>
    public ValueDictionary<string, string>? Units { get; init; }

    public WireSizeDisplay? WireSizeDisplay { get; init; }

    /// <summary><paramref name="document"/> (a new project) with these defaults.</summary>
    public ProjectDocument ApplyTo(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var settings = document.Settings with
        {
            Units = Units ?? document.Settings.Units,
            WireSizeDisplay = WireSizeDisplay ?? document.Settings.WireSizeDisplay,
        };
        return document with
        {
            Locations = Locations is { } locations ? ValueDictionary.FromValues(locations.DistinctBy(l => l.Code), l => l.Code) : document.Locations,
            Settings = settings,
        };
    }
}
