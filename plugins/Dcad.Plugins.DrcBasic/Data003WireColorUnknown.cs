// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>DATA003 (Warning): a wire color code is not in the project color table (docs/06 section 8).</summary>
public sealed class Data003WireColorUnknown : IDrcRule
{
    public string Id => "DATA003";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        var doc = context.Document;
        foreach (var wire in doc.Wires.Values)
        {
            var codes = wire.Color.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            foreach (var code in codes.Where(c => !doc.ColorTable.ContainsKey(c)))
            {
                yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.data003", $"Wire color '{code}' is not in the project color table.")
                {
                    Subjects = ValueList.From([$"wire:{wire.Id}"]),
                };
            }
        }
    }
}
