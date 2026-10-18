// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>One row of an ECU / controller I/O list (ADR 0015).</summary>
public sealed record IoAssignment
{
    public required LocalPinRef Pin { get; init; }

    public string SignalName { get; init; } = string.Empty;

    public required IoKind ConfiguredKind { get; init; }

    public DeviceId? LoadDeviceId { get; init; }

    public double? LoadCurrentA { get; init; }

    public string Notes { get; init; } = string.Empty;
}
