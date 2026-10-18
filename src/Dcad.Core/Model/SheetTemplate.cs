// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Paper size, zone grid and title block fields of a sheet (ISO 5457 / ISO 7200 defaults).</summary>
public sealed record SheetTemplate
{
    public required string Id { get; init; }

    public required string Paper { get; init; }

    public PaperOrientation Orientation { get; init; }

    public required double WidthMm { get; init; }

    public required double HeightMm { get; init; }

    public required int ZoneColumns { get; init; }

    public required int ZoneRows { get; init; }

    public ValueList<string> TitleBlockFields { get; init; } = [];
}
