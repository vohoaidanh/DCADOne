// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>Which cavity, terminal and seal a pin uses in a harness-side connector.</summary>
public sealed record CavityAssignment
{
    public required string CavityId { get; init; }

    public PartId? TerminalPartId { get; init; }

    public PartId? SealPartId { get; init; }
}
