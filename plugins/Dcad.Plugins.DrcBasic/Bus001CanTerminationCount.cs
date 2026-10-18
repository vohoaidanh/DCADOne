// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>BUS001 (Warning): a CAN network without exactly two 120 ohm terminations (docs/06 section 8).</summary>
public sealed class Bus001CanTerminationCount : IDrcRule
{
    public string Id => "BUS001";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        foreach (var network in context.Document.Networks.Values.Where(n => n.Kind is BusKind.Can or BusKind.CanFd))
        {
            var count = network.Terminations.Count(t => Math.Abs(t.ResistanceOhm - 120) < 0.5);
            if (count != 2)
            {
                yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.bus001",
                    $"Network '{network.Name}' has {count} 120 ohm termination(s); CAN requires exactly two.")
                {
                    Subjects = ValueList.From([$"network:{network.Id}"]),
                };
            }
        }
    }
}
