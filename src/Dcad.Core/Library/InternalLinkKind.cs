// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>Electrical path inside a part. Only <see cref="Short"/> merges nets.</summary>
public enum InternalLinkKind
{
    /// <summary>A direct electrical connection (bridge, splice); merges nets.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1720", Justification = "Electrical term (short circuit / bridge), not a type name.")]
    Short,
    Fuse,
    Coil,
    ContactNO,
    ContactNC,
    Load,
    Other,
}
