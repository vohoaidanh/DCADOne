// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>An area of the vehicle. <see cref="HarnessId"/> is the rule assigning its connectors to a harness.</summary>
public sealed record Location(string Code, string Name)
{
    public HarnessId? HarnessId { get; init; }
}
