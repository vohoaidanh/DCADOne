// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Engine.Devices;
using Dcad.Sdk.Drc;

namespace Dcad.Plugins.DrcBasic;

/// <summary>
/// DATA006 (Warning, MD-06): a pin of a device shown by two generated symbols (a stand-in's pin subsets, until P6). A function
/// drawn twice is impossible (ADR 0023 §3: the validator refuses it), as is drawing a function the part lacks.
/// </summary>
public sealed class Data006PieceDrawnTwice : IDrcRule
{
    public string Id => "DATA006";

    public IEnumerable<DrcIssue> Check(DrcContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var document = context.Document;
        foreach (var (deviceId, pieces) in FunctionPlacements.All(document, context.Catalog).OrderBy(e => document.Devices[e.Key].Tag, StringComparer.Ordinal))
        {
            var tag = document.Devices[deviceId].Tag;
            foreach (var piece in pieces.Where(p => p.Placements.Count > 1))
            {
                var name = piece.Role ?? $"{piece.Pin!.Value.Port}:{piece.Pin!.Value.Pin}";
                var where = string.Join(", ", piece.Placements.Select(p => p.Location.ToString()));
                yield return new DrcIssue(Id, DrcSeverity.Warning, "drc.data006", $"{tag} · {name} is drawn twice ({where}).")
                {
                    Subjects = ValueList.From(piece.Placements.Select(p => $"symbol:{p.Symbol}")),
                };
            }
        }
    }
}
