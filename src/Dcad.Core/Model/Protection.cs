// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>Tape, conduit or sleeve on a segment.</summary>
public sealed record Protection(ProtectionKind Kind)
{
    public PartId? PartId { get; init; }

    /// <summary>E.g. <c>50% overlap</c>.</summary>
    public string? Coverage { get; init; }

    public double? StartOffsetMm { get; init; }

    public double? EndOffsetMm { get; init; }
}
