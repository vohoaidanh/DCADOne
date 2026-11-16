// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// Resets wire drawings to automatic routing, or gives them a manual profile (CMD-ROUTING). Auto drops the vertices;
/// Manual takes <paramref name="Vertices"/>, or keeps what a drawing has when they are not given.
/// </summary>
public sealed record SetWireRouting(SheetId SheetId, ValueList<WireGraphicId> Graphics, WireRouting Routing, ValueList<Point2>? Vertices = null) : DocumentCommand
{
    public override string Description => Routing == WireRouting.Auto ? "Reset routing" : "Reshape wire";

    public override string DescriptionKey => Routing == WireRouting.Auto ? "SetWireRouting.Auto" : "SetWireRouting";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        ArgumentNullException.ThrowIfNull(Graphics);
        var graphics = sheet.WireGraphics;
        foreach (var id in Graphics.Distinct())
        {
            if (!graphics.ContainsKey(id))
            {
                return CommandErrors.NotFound("Graphic", id);
            }

            graphics = graphics.Update(id, g => g with
            {
                Routing = Routing,
                Vertices = Routing == WireRouting.Auto ? [] : Vertices ?? g.Vertices,
            });
        }

        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, sheet with { WireGraphics = graphics }) });
    }
}
