// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project;

public enum ProjectFileKind
{
    None,
    Project,
    Devices,
    Wires,
    Cables,
    Networks,
    Sheet,
    Harness,
    Part,
    Symbol,
    PlotFrame,

    /// <summary>CR-35 step 7: a library title block, <c>titleblocks/&lt;namespace&gt;/&lt;name&gt;.json</c>.</summary>
    TitleBlock,
    Extension,
}
