// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>ELEC001 (Warning): wire CSA below RecommendedCsaMm2 of either pin (docs/06 section 8).</summary>
public sealed class Elec001CsaBelowRecommended : IDrcRule
{
    public string Id => "ELEC001";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        foreach (var wire in doc.Wires.Values)
        {
            foreach (var pin in new[] { wire.A, wire.B })
            {
                var recommended = RecommendedCsa(doc, context.Catalog, pin);
                if (recommended is { } min && wire.CsaMm2 < min)
                {
                    yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.elec001",
                        $"Wire '{wire.Number}' is {wire.CsaMm2} mm2, below the {min} mm2 recommended for pin '{pin}'.")
                    {
                        Subjects = ValueList.From([$"wire:{wire.Id}"]),
                    };
                }
            }
        }
    }

    private static double? RecommendedCsa(ProjectDocument doc, IPartCatalog catalog, PinRef pin) =>
        doc.Devices.TryGetValue(pin.Device, out var device) && PartResolver.TryResolve(doc, catalog, device.PartId, out var part)
            ? PartPins.FindPinDef(part, pin.Local)?.RecommendedCsaMm2
            : null;
}
