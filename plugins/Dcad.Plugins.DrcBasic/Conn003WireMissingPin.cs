// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>CONN003 (Error): a wire references a pin that does not exist (docs/06 section 8).</summary>
public sealed class Conn003WireMissingPin : IDrcRule
{
    public string Id => "CONN003";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        foreach (var wire in doc.Wires.Values)
        {
            foreach (var end in new[] { WireEnd.A, WireEnd.B })
            {
                var pin = wire.End(end);
                if (!PinExists(doc, context.Catalog, pin))
                {
                    yield return new DrcIssue(Id, DrcSeverity.Error, "drc.conn003", $"Wire '{wire.Number}' end {end} references unknown pin '{pin}'.")
                    {
                        Subjects = ValueList.From([$"wire:{wire.Id}"]),
                    };
                }
            }
        }
    }

    private static bool PinExists(ProjectDocument doc, IPartCatalog catalog, PinRef pin) =>
        doc.Devices.TryGetValue(pin.Device, out var device)
        && PartResolver.TryResolve(doc, catalog, device.PartId, out var part)
        && PartPins.Contains(part, pin.Local, device.DynamicPinCount);
}
