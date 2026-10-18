// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>Kind of topology node.</summary>
public enum NodeKind
{
    Branch,
    Connector,
    Splice,
    Grommet,
    Fixing,
    Ground,
    Label,
}
