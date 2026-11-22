// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// DATA007 (Info, CR-23): a device with no location. Harness work splits wires by where their devices sit, so a project
/// heading there wants every device placed; until then it is only a note, one per device.
/// </summary>
public sealed class Data007DeviceWithoutLocation : IDrcRule
{
    public string Id => "DATA007";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var device in context.Document.Devices.Values.Where(d => string.IsNullOrWhiteSpace(d.Location)).OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            yield return new DrcIssue(Id, DrcSeverity.Info, "drc.data007", $"Device '{device.Tag}' has no location.")
            {
                Subjects = ValueList.From([$"device:{device.Id}"]),
            };
        }
    }
}
