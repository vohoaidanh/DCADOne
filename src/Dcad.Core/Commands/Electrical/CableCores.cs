// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Commands.Electrical;

/// <summary>Keeps the two directions of the cable/wire link consistent.</summary>
internal static class CableCores
{
    public static ProjectDocument Link(ProjectDocument document, CableId cable, string core, WireId wire)
    {
        var result = Unlink(document, wire);
        if (!result.Wires.TryGetValue(wire, out var w))
        {
            return result with { Cables = result.Cables.Update(cable, c => c with { Cores = c.Cores.SetItem(core, wire) }) };
        }

        return result with
        {
            Wires = result.Wires.SetItem(wire, w with { CableId = cable, CoreId = core }),
            Cables = result.Cables.Update(cable, c => c with { Cores = c.Cores.SetItem(core, wire) }),
        };
    }

    public static ProjectDocument Unlink(ProjectDocument document, WireId wire) =>
        document with
        {
            Cables = document.Cables.UpdateAll(c => c with { Cores = c.Cores.RemoveWhere(kv => kv.Value == wire) }),
            Wires = document.Wires.TryGetValue(wire, out var w) && w.CableId is not null
                ? document.Wires.SetItem(wire, w with { CableId = null, CoreId = null })
                : document.Wires,
        };
}
