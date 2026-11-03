// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Canvas.Tools;

/// <summary>The modifier keys held during a pointer event.</summary>
[Flags]
public enum ToolModifiers
{
    None = 0,
    Shift = 1,
    Ctrl = 2,

    /// <summary>No snapping (CV-05, SE-04).</summary>
    Alt = 4,
}
