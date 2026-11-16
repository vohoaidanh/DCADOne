// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>
/// Turns symbols as a group around <see cref="Centre"/> (SE-07, SE-08): rotates them by <see cref="By"/>, or mirrors them
/// across the vertical line through the centre - each symbol on its own insertion point as before, and its place about the centre
/// with it. One symbol around its own insertion point stays where it is. The Manual wire drawings between the turned symbols
/// turn with them; one with a single end on a turned symbol goes back to automatic routing (<see cref="WiresGoingAuto"/>).
/// </summary>
public sealed record TurnSymbols(SheetId SheetId, ValueList<SymbolInstanceId> Symbols, Point2 Centre, Rotation By, bool Mirror = false) : DocumentCommand
{
    public override string Description
    {
        get
        {
            var count = Symbols.Distinct().Count();
            var what = Mirror ? "Mirror" : "Rotate";
            return count == 1 ? $"{what} symbol" : $"{what} {count} symbols";
        }
    }

    public override string DescriptionKey => (Mirror ? "TurnSymbols.Mirror" : "TurnSymbols.Rotate") + (Symbols.Distinct().Count() == 1 ? ".One" : string.Empty);

    public override IReadOnlyList<string> DescriptionArguments => [$"{Symbols.Distinct().Count()}"];

    /// <summary>How many Manual drawings turning <paramref name="symbols"/> sends back to automatic routing.</summary>
    public static int WiresGoingAuto(Sheet sheet, IEnumerable<SymbolInstanceId> symbols)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(symbols);
        return SymbolWireFollow.CountGoingAuto(sheet, symbols.ToHashSet());
    }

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

        var turned = Symbols.ToHashSet();
        var symbols = sheet.Symbols;
        foreach (var id in turned)
        {
            symbols = symbols.Update(id, s => s with
            {
                Position = Place(s.Position),
                Rotation = Mirror ? (Rotation)((4 - (int)s.Rotation) % 4) : s.Rotation.Add(By),
                Mirrored = Mirror ? !s.Mirrored : s.Mirrored,
            });
        }

        var turnedSheet = sheet with { Symbols = symbols, WireGraphics = SymbolWireFollow.Apply(sheet, turned, Place) };
        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, turnedSheet) });
    }

    /// <summary>Where a point of the page goes: turned about the centre, or across the vertical line through it.</summary>
    private Point2 Place(Point2 point)
    {
        var (dx, dy) = (point.X - Centre.X, point.Y - Centre.Y);
        if (Mirror)
        {
            return new Point2(Centre.X - dx, point.Y);
        }

        var turned = new Point2(dx, dy).Rotate(By);
        return new Point2(Centre.X + turned.X, Centre.Y + turned.Y);
    }
}
