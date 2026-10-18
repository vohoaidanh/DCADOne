// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>ELEC003 (Warning): load current exceeds the ECU output channel rating (docs/06 section 8, ADR 0015).</summary>
public sealed class Elec003LoadExceedsRating : IDrcRule
{
    public string Id => "ELEC003";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        foreach (var device in doc.Devices.Values)
        {
            if (!PartResolver.TryResolve(doc, context.Catalog, device.PartId, out var part))
            {
                continue;
            }

            foreach (var assignment in device.IoAssignments.Values)
            {
                var max = PartPins.FindPinDef(part, assignment.Pin)?.Io?.MaxCurrentA;
                if (max is not { } maxCurrent)
                {
                    continue;
                }

                var load = LoadCurrent(doc, context.Catalog, assignment);
                if (load is { } current && current > maxCurrent)
                {
                    yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec003",
                        $"Device '{device.Tag}' pin '{assignment.Pin}' load current {current} A exceeds the channel rating of {maxCurrent} A.")
                    {
                        Subjects = ValueList.From([$"device:{device.Id}:io:{assignment.Pin}"]),
                    };
                }
            }
        }
    }

    private static double? LoadCurrent(ProjectDocument doc, IPartCatalog catalog, IoAssignment assignment)
    {
        if (assignment.LoadCurrentA is { } given)
        {
            return given;
        }

        if (assignment.LoadDeviceId is { } loadId
            && doc.Devices.TryGetValue(loadId, out var load)
            && PartResolver.TryResolve(doc, catalog, load.PartId, out var loadPart)
            && loadPart.Attributes.TryGetValue("RatedCurrentA", out var text)
            && double.TryParse(text, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        return null;
    }
}
