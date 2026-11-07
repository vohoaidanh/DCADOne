// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// PASTE (SE-10): the clipboard follows the pointer as a ghost, held by its centre on the grid; a click pastes it there, as
/// one undo step, and the tool stays for the next copy until Esc. What was pasted is left selected (<see cref="TakePasted"/>).
/// </summary>
public sealed class PasteTool(SheetClipboard clipboard, IPartCatalog catalog) : ITool
{
    private IReadOnlyList<EntityRef>? _pasted;

    /// <summary>What the last click pasted, once; null when nothing was pasted since.</summary>
    public IReadOnlyList<EntityRef>? TakePasted()
    {
        var pasted = _pasted;
        _pasted = null;
        return pasted;
    }

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var result = clipboard.Paste(context.Document, catalog, context.SheetId, DeltaTo(context, worldPoint));
        context.Commands.Add(result.Command);
        _pasted = result.Pasted;
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var delta = DeltaTo(context, worldPoint);
        context.State.Moving = new MoveGhost(
            [.. clipboard.Symbols.Select(s => new GhostSymbol(s.Look, s.Symbol.Position + delta, s.Symbol.Rotation, s.Symbol.Mirrored))],
            [.. clipboard.Wires.Select(w => (IReadOnlyList<Point2>)[.. w.Path.Select(p => p + delta)])],
            [.. clipboard.Boxes.Select(b => new Rect2(b.MinX + delta.X, b.MinY + delta.Y, b.MaxX + delta.X, b.MaxY + delta.Y))]);
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.State.Moving = null;
    }

    /// <summary>How far the clipboard moves for the pointer at <paramref name="worldPoint"/>: its centre goes to the grid point there.</summary>
    private Point2 DeltaTo(ToolContext context, Point2 worldPoint)
    {
        var at = context.SnapToGrid?.Invoke(worldPoint) ?? worldPoint;
        return new Point2(at.X - clipboard.Origin.X, at.Y - clipboard.Origin.Y);
    }
}
