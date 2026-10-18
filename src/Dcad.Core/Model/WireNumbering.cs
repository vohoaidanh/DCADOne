// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

public sealed record WireNumbering
{
    public WireNumberingScheme Scheme { get; init; }

    public int Start { get; init; } = 1;

    public string Prefix { get; init; } = string.Empty;
}
