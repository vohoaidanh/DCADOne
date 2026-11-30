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

    /// <summary>CR-35 step 8 (TB-13): the plot frame new pages take (<see cref="ProjectSettings.DefaultPlotFrameId"/>); null = the built-in one.</summary>
    public string? PlotFrameId { get; init; }

    /// <summary><paramref name="document"/> (a new project) with these defaults. The plot frame is taken from the project, else
    /// from <paramref name="library"/>, else from the shipped ones, and copied in without its library; one nobody has is skipped.</summary>
    public ProjectDocument ApplyTo(ProjectDocument document, IEnumerable<PlotFrame>? library = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var frames = document.PlotFrames;
        var defaultFrame = document.Settings.DefaultPlotFrameId;
        if (PlotFrameId is { Length: > 0 } id)
        {
            var frame = frames.TryGetValue(id, out var own) ? own
                : library?.FirstOrDefault(f => f.Id == id) ?? (PlotFrameDefaults.Shipped.TryGetValue(id, out var shipped) ? shipped : null);
            if (frame is not null)
            {
                frames = frames.SetItem(id, frame with { SourceLibrary = null });
                defaultFrame = id;
            }
        }

        var settings = document.Settings with
        {
            Units = Units ?? document.Settings.Units,
            WireSizeDisplay = WireSizeDisplay ?? document.Settings.WireSizeDisplay,
            DefaultPlotFrameId = defaultFrame,
        };
        return document with
        {
            Locations = Locations is { } locations ? ValueDictionary.FromValues(locations.DistinctBy(l => l.Code), l => l.Code) : document.Locations,
            PlotFrames = frames,
            Settings = settings,
        };
    }
}
