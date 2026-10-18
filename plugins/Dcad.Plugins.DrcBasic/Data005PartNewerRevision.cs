// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>DATA005 (Info): an embedded part has a newer revision in its source library (docs/06 section 8, ADR 0012).</summary>
public sealed class Data005PartNewerRevision : IDrcRule
{
    public string Id => "DATA005";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        foreach (var part in context.Document.LocalParts.Values.Where(p => p.SourceLibrary is not null))
        {
            if (context.Catalog.TryGetPart(part.Id, out var latest) && latest.Revision > part.Revision)
            {
                yield return new DrcIssue(Id, DrcSeverity.Info, "drc.data005",
                    $"Part '{part.Id}' is at revision {part.Revision}; library '{part.SourceLibrary}' has revision {latest.Revision}.")
                {
                    Subjects = ValueList.From([$"part:{part.Id}"]),
                };
            }
        }
    }
}
