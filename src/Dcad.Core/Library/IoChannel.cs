// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>Description of an ECU / controller channel on a pin (ADR 0015).</summary>
public sealed record IoChannel
{
    public required IoKind Kind { get; init; }

    /// <summary>Other kinds the channel can be configured to (e.g. DI or AI on the same pin).</summary>
    public ValueList<IoKind> AltKinds { get; init; } = [];

    public double? MaxCurrentA { get; init; }

    public double? PeakCurrentA { get; init; }

    public double? PwmMaxHz { get; init; }

    public double? RangeMin { get; init; }

    public double? RangeMax { get; init; }

    public string? Unit { get; init; }

    /// <summary>Vendor channel name, e.g. <c>OUT_HS_03</c>.</summary>
    public string ChannelName { get; init; } = string.Empty;

    public bool Supports(IoKind kind) => kind == Kind || AltKinds.Contains(kind);
}
