// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Engine.Electrical;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>BUS001 (Warning): a CAN network without exactly two 120 ohm terminations (docs/06 section 8).</summary>
public sealed class Bus001CanTerminationCount : IDrcRule
{
    public string Id => "BUS001";

    /// <summary>CR-31: the check the Networks table says too (<see cref="Networks.Check"/>), one place for both.</summary>
    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var network in context.Document.Networks.Values)
        {
            foreach (var issue in Networks.Check(context.Document, network).Where(i => i.Kind == NetworkIssueKind.TerminationCount))
            {
                yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.bus001",
                    $"Network '{network.Name}' has {issue.Count} 120 ohm termination(s); CAN requires exactly two.")
                {
                    Subjects = ValueList.From([$"network:{network.Id}"]),
                };
            }
        }
    }
}
