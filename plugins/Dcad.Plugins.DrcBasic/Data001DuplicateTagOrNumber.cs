// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>DATA001 (Error): duplicate device tag or wire number (docs/06 section 8).</summary>
public sealed class Data001DuplicateTagOrNumber : IDrcRule
{
    public string Id => "DATA001";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        foreach (var group in doc.Devices.Values.GroupBy(d => d.Tag.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Key.Length > 0 && g.Count() > 1))
        {
            foreach (var device in group)
            {
                yield return new DrcIssue(Id, DrcSeverity.Error, "drc.data001", $"Device tag '{group.Key}' is used more than once.")
                {
                    Subjects = ValueList.From([$"device:{device.Id}"]),
                };
            }
        }

        foreach (var group in doc.Wires.Values.GroupBy(w => w.Number.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Key.Length > 0 && g.Count() > 1))
        {
            foreach (var wire in group)
            {
                yield return new DrcIssue(Id, DrcSeverity.Error, "drc.data001", $"Wire number '{group.Key}' is used more than once.")
                {
                    Subjects = ValueList.From([$"wire:{wire.Id}"]),
                };
            }
        }
    }
}
