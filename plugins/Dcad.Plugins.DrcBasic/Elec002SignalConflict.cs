// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>ELEC002 (Warning): signal name conflict within one net (docs/06 section 8; Net.SignalConflict).</summary>
public sealed class Elec002SignalConflict : IDrcRule
{
    public string Id => "ELEC002";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        foreach (var net in context.Derived.Nets.All.Where(n => n.SignalConflict))
        {
            yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec002",
                DrcText.Of("elec002", string.Join(", ", net.WireIds.Select(w => context.Document.Wires.TryGetValue(w, out var wire) ? wire.Number : "?"))))
            {
                Subjects = ValueList.From(net.WireIds.Select(w => $"wire:{w}")),
            };
        }
    }
}
