// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Library;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// DATA010 (Info): a page's plot frame prints fields that have no value, neither the page's nor the project's (CR-46) - one per page,
/// so a whole set is looked through before it is released. The day of a sign-off is only missed once somebody has signed.
/// </summary>
public sealed class Data010PageFieldMissing : IDrcRule
{
    public string Id => "DATA010";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var doc = context.Document;
        var printed = new Dictionary<string, IReadOnlyList<FrameField>>(StringComparer.Ordinal);
        foreach (var sheet in doc.Sheets.Values.OrderBy(s => s.Number))
        {
            if (!doc.PlotFrames.TryGetValue(sheet.PlotFrameId, out var frame))
            {
                continue;
            }

            if (!printed.TryGetValue(frame.Id, out var fields))
            {
                printed[frame.Id] = fields = FrameFields.Of(frame);
            }

            var missing = fields.Where(f => FrameFields.ValueOf(doc, sheet, f).Length == 0
                && (f.DateOf is null || FrameFields.ValueOf(doc, sheet, FrameFields.Find(f.DateOf)!).Length > 0)).ToList();
            if (missing.Count > 0)
            {
                var names = string.Join(", ", missing.Select(f => FrameFieldNames.InLanguage(f, CultureInfo.InvariantCulture)));
                yield return new DrcIssue(Id, DrcSeverity.Info, "drc.data010", $"Page {sheet.Number}: the title block has no {names}.")
                {
                    Subjects = ValueList.From([$"sheet:{sheet.Id}"]),
                };
            }
        }
    }
}
