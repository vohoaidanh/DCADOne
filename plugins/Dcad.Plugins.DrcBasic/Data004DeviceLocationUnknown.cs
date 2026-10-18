// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>DATA004 (Warning): a device location code is not in the project location list (docs/06 section 8).</summary>
public sealed class Data004DeviceLocationUnknown : IDrcRule
{
    public string Id => "DATA004";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        foreach (var device in doc.Devices.Values.Where(d => d.Location is { Length: > 0 } code && !doc.Locations.ContainsKey(code)))
        {
            yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.data004", $"Device '{device.Tag}' has unknown location '{device.Location}'.")
            {
                Subjects = ValueList.From([$"device:{device.Id}"]),
            };
        }
    }
}
