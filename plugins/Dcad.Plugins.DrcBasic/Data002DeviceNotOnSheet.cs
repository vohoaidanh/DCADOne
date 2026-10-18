// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>DATA002 (Info): a device is not placed on any sheet (docs/06 section 8).</summary>
public sealed class Data002DeviceNotOnSheet : IDrcRule
{
    public string Id => "DATA002";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        var placed = doc.Sheets.Values.SelectMany(s => s.Symbols.Values).Select(s => s.DeviceId).ToHashSet();
        foreach (var device in doc.Devices.Values.Where(d => !placed.Contains(d.Id)))
        {
            yield return new DrcIssue(Id, DrcSeverity.Info, "drc.data002", $"Device '{device.Tag}' is not placed on any sheet.")
            {
                Subjects = ValueList.From([$"device:{device.Id}"]),
            };
        }
    }
}
