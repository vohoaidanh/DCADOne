// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// DATA009 (Warning, P7, ADR 0023 §3): the device's part has a function the device lacks - the part gained it after the device
/// took the part (a library update). Change part or Update parts gives the device the part's functions again.
/// </summary>
public sealed class Data009PartFunctionMissing : IDrcRule
{
    public string Id => "DATA009";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var document = context.Document;
        foreach (var device in document.Devices.Values.OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            if (!DeviceParts.TryMain(document, context.Catalog, device, out var part))
            {
                continue;
            }

            var held = device.Functions.Values.Select(f => f.PartFunction).OfType<string>().ToHashSet(StringComparer.Ordinal);
            var missing = PartFunctions.Of(document, context.Catalog, part).Select(f => f.Id).Where(id => !held.Contains(id)).ToList();
            if (missing.Count > 0)
            {
                yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.data009",
                    $"Device '{device.Tag}' lacks function(s) {string.Join(", ", missing)} of its part '{part.Id}'; change the part or update parts.")
                {
                    Subjects = ValueList.From([$"device:{device.Id}"]),
                };
            }
        }
    }
}
