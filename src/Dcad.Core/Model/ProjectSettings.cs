// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

public sealed record ProjectSettings
{
    /// <summary>Name of the color preset the color table was created from.</summary>
    public string ColorPreset { get; init; } = ColorPresets.Iec60757Name;

    public WireNumbering WireNumbering { get; init; } = new();

    /// <summary>CR-24: wire sizes shown in mm² or as AWG gauges (<see cref="WireSizes"/>); stored in mm² always.</summary>
    public WireSizeDisplay WireSizeDisplay { get; init; }

    /// <summary>CR-24: the unit each quantity is shown in, by quantity id (<see cref="Library.DisplayUnits"/>); a quantity not
    /// listed is shown in the unit that reads best.</summary>
    public ValueDictionary<string, string> Units { get; init; } = ValueDictionary<string, string>.Empty;

    public double DefaultWireEndAllowanceMm { get; init; } = 30;

    public double BundleFactor { get; init; } = 1.25;

    public double DefaultSegmentToleranceMm { get; init; } = 10;

    public PrintSettings Print { get; init; } = new();

    public string DefaultSheetTemplateId { get; init; } = SheetTemplateDefaults.A3LandscapeId;

    public DrawingSettings Drawing { get; init; } = new();
}
