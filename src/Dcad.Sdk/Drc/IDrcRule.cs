// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Sdk.Drc;

/// <summary>A design rule contributed by a plugin (docs/15-extensibility.md). Stateless: one instance checks any document.</summary>
public interface IDrcRule
{
    /// <summary>Stable rule id, e.g. "CONN001". Every issue Check returns must carry this id.</summary>
    string Id { get; }

    IEnumerable<DrcIssue> Check(DrcContext context);
}
