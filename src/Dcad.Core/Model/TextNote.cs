// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>A free (non-electrical) text on a sheet.</summary>
public sealed record TextNote
{
    public required TextNoteId Id { get; init; }

    public required string Text { get; init; }

    public Point2 Position { get; init; }

    public double HeightMm { get; init; } = 2.5;
}
