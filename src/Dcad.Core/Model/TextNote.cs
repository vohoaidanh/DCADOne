// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>A free (non-electrical) text note on a sheet (CORE-A2, CORE-A5).</summary>
public sealed record TextNote
{
    public required TextNoteId Id { get; init; }

    public required string Text { get; init; }

    public Point2 Position { get; init; }

    public double HeightMm { get; init; } = 2.5;

    public Rotation Rotation { get; init; } = Rotation.R0;

    public HorizontalAlign HAlign { get; init; } = HorizontalAlign.Left;

    public VerticalAlign VAlign { get; init; } = VerticalAlign.Baseline;

    public bool Bold { get; init; }

    public bool Italic { get; init; }

    public bool Framed { get; init; }

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
