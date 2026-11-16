// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>How <see cref="AlignSymbols"/> lines symbols up.</summary>
public enum SymbolAlignment
{
    Left,
    Centre,
    Right,
    Top,
    Middle,
    Bottom,
    DistributeHorizontally,
    DistributeVertically,
}

/// <summary>
/// Aligns symbols by their insertion points (SE-13), which sit on the pin grid, so they stay on it: to the leftmost, rightmost,
/// top or bottom one, or to the middle (on the grid); or spaces three or more evenly between the two outermost. A locked symbol
/// stays where it is but still counts for the edges. The Manual wires of a symbol that moves go back to automatic routing.
/// </summary>
public sealed record AlignSymbols(SheetId SheetId, ValueList<SymbolInstanceId> Symbols, SymbolAlignment Alignment) : DocumentCommand
{
    /// <summary>The pin grid, mm: a middle or an even space lands on it.</summary>
    private const double GridMm = 2.5;

    public override string Description =>
        Alignment is SymbolAlignment.DistributeHorizontally or SymbolAlignment.DistributeVertically
            ? $"Distribute {Symbols.Distinct().Count()} symbols"
            : $"Align {Symbols.Distinct().Count()} symbols";

    public override string DescriptionKey =>
        Alignment is SymbolAlignment.DistributeHorizontally or SymbolAlignment.DistributeVertically ? "AlignSymbols.Distribute" : "AlignSymbols";

    public override IReadOnlyList<string> DescriptionArguments => [$"{Symbols.Distinct().Count()}"];

    /// <summary>How many Manual drawings go back to automatic routing because a symbol they end on moves.</summary>
    public static int WiresGoingAuto(Sheet sheet, IEnumerable<SymbolInstanceId> moved)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(moved);
        return SymbolWireFollow.CountTouching(sheet, moved.ToHashSet());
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

        var ids = Symbols.Distinct().ToList();
        var distribute = Alignment is SymbolAlignment.DistributeHorizontally or SymbolAlignment.DistributeVertically;
        if (ids.Count < (distribute ? 3 : 2))
        {
            return CommandResult.Failure("ALIGN_TOO_FEW", distribute ? "Distributing needs three symbols." : "Aligning needs two symbols.", SheetId.ToString());
        }

        var targets = Targets(ids.Select(id => (id, sheet.Symbols[id].Position)).ToList());
        var moved = new HashSet<SymbolInstanceId>();
        var symbols = sheet.Symbols;
        foreach (var (id, to) in targets)
        {
            var symbol = sheet.Symbols[id];
            if (symbol.Position != to && !SymbolLock.IsLocked(symbol))
            {
                symbols = symbols.Update(id, s => s with { Position = to });
                moved.Add(id);
            }
        }

        var aligned = sheet with { Symbols = symbols, WireGraphics = SymbolWireFollow.ToAuto(sheet, moved) };
        return CommandResult.Success(document with { Sheets = document.Sheets.SetItem(SheetId, aligned) });
    }

    private List<(SymbolInstanceId Id, Point2 To)> Targets(List<(SymbolInstanceId Id, Point2 At)> items)
    {
        var (minX, maxX) = (items.Min(i => i.At.X), items.Max(i => i.At.X));
        var (minY, maxY) = (items.Min(i => i.At.Y), items.Max(i => i.At.Y));
        switch (Alignment)
        {
            case SymbolAlignment.Left:
                return [.. items.Select(i => (i.Id, new Point2(minX, i.At.Y)))];
            case SymbolAlignment.Right:
                return [.. items.Select(i => (i.Id, new Point2(maxX, i.At.Y)))];
            case SymbolAlignment.Centre:
                return [.. items.Select(i => (i.Id, new Point2(OnGrid((minX + maxX) / 2), i.At.Y)))];
            case SymbolAlignment.Top:
                return [.. items.Select(i => (i.Id, new Point2(i.At.X, maxY)))]; // the page's Y runs up
            case SymbolAlignment.Bottom:
                return [.. items.Select(i => (i.Id, new Point2(i.At.X, minY)))];
            case SymbolAlignment.Middle:
                return [.. items.Select(i => (i.Id, new Point2(i.At.X, OnGrid((minY + maxY) / 2))))];
            case SymbolAlignment.DistributeHorizontally:
                return Spread(items.OrderBy(i => i.At.X).ToList(), minX, maxX, horizontal: true);
            default:
                return Spread(items.OrderBy(i => i.At.Y).ToList(), minY, maxY, horizontal: false);
        }
    }

    /// <summary>The ordered symbols with equal steps between the first and the last, which stay; each step on the grid.</summary>
    private static List<(SymbolInstanceId Id, Point2 To)> Spread(List<(SymbolInstanceId Id, Point2 At)> ordered, double first, double last, bool horizontal)
    {
        var step = (last - first) / (ordered.Count - 1);
        return [.. ordered.Select((item, index) =>
        {
            var along = index == 0 ? first : index == ordered.Count - 1 ? last : OnGrid(first + (index * step));
            return (item.Id, horizontal ? new Point2(along, item.At.Y) : new Point2(item.At.X, along));
        })];
    }

    private static double OnGrid(double mm) => Math.Round(mm / GridMm, MidpointRounding.AwayFromZero) * GridMm;
}
