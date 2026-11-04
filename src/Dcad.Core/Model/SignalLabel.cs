// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>Names a signal on a sheet. Labels never create connections.</summary>
public sealed record SignalLabel
{
    public required SignalLabelId Id { get; init; }

    public required string SignalName { get; init; }

    public Point2 Position { get; init; }

    public WireId? AttachedWireId { get; init; }

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
