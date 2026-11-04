// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>How a wire drawing gets its path (WR-03).</summary>
public enum WireRouting
{
    /// <summary>No stored vertices: the path is computed from its two ends whenever it is drawn.</summary>
    Auto,

    /// <summary>The stored vertices are the user's profile.</summary>
    Manual,
}
