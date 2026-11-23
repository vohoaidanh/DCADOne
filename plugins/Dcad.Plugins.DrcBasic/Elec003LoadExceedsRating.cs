// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Engine.Electrical;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>ELEC003 (Warning): load current exceeds the ECU output channel rating (docs/06 section 8, ADR 0015).</summary>
public sealed class Elec003LoadExceedsRating : IDrcRule
{
    public string Id => "ELEC003";

    /// <summary>CR-31: the channels <see cref="IoList"/> finds over rating - the load an assignment gives, else the one the
    /// wiring reaches; its current from the assignment, else the load part's rated current.</summary>
    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var row in IoList.Build(context.Document, context.Catalog).Where(r => r.Status == IoStatus.OverRating))
        {
            yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec003",
                $"Device '{row.DeviceTag}' pin '{row.Pin}' load current {row.LoadCurrentA} A exceeds the channel rating of {row.RatingA} A.")
            {
                Subjects = ValueList.From([$"device:{row.Device}:io:{row.Pin}"]),
            };
        }
    }
}
