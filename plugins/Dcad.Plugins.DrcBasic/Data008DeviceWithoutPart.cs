// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// DATA008 (Info, P7, ADR 0023 §3): a device with no part - drawn from symbols and not yet given one. Allowed (EPLAN), but
/// the BOM lists it apart until it has one; one note per device. Splices, ground points and inline connectors never have one.
/// </summary>
public sealed class Data008DeviceWithoutPart : IDrcRule
{
    public string Id => "DATA008";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        foreach (var device in context.Document.Devices.Values.Where(d => DeviceParts.LacksPart(d) && !ConnectionDevices.Is(d)).OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            yield return new DrcIssue(Id, DrcSeverity.Info, "drc.data008", $"Device '{device.Tag}' has no part yet.")
            {
                Subjects = ValueList.From([$"device:{device.Id}"]),
            };
        }
    }
}
