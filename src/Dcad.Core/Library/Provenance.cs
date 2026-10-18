// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Where part data came from and under which license (ADR 0010).</summary>
public sealed record Provenance(string Source)
{
    public string? File { get; init; }

    public DateTimeOffset? ImportedAt { get; init; }

    public string? License { get; init; }
}
