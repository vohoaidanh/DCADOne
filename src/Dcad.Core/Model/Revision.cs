// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A released revision of the project.</summary>
public sealed record Revision(string Rev, DateTimeOffset Date, string Author, string Description)
{
    public ValueList<HarnessId> ReleasedHarnessIds { get; init; } = [];

    /// <summary>CR-48: the fingerprint of the project as it was released, to tell later whether it has changed since; null when
    /// the revision was entered without one. Revisions and the locks of wire numbers are not part of it.</summary>
    public string? Fingerprint { get; init; }
}
