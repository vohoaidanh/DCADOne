// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Moves symbols; attached wire drawings follow because their endpoints come from the anchors. A Manual drawing with both
/// ends on moved symbols moves whole; with one end it goes back to automatic routing (<see cref="SymbolWireFollow"/>).</summary>
public sealed record MoveSymbols(SheetId SheetId, ValueList<SymbolInstanceId> Symbols, Point2 Delta) : DocumentCommand
{
    public override string Description => "Move symbols";

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return CommandErrors.NotFound("Sheet", SheetId);
        }

        ArgumentNullException.ThrowIfNull(Symbols);
        if (Symbols.Any(id => !sheet.Symbols.ContainsKey(id)))
        {
            return CommandErrors.NotFound("Symbol", Symbols.First(id => !sheet.Symbols.ContainsKey(id)));
        }

        var symbols = sheet.Symbols;
        foreach (var id in Symbols.Distinct())
        {
            symbols = symbols.Update(id, s => s with { Position = s.Position + Delta });
        }

        var moved = sheet with { Symbols = symbols, WireGraphics = SymbolWireFollow.Apply(sheet, Symbols.ToHashSet(), v => v + Delta) };
        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, moved) });
    }
}
