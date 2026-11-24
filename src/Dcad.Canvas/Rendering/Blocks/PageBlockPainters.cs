// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Rendering.Blocks;

/// <summary>Draws one kind of <see cref="PageBlock"/> (CR-34). Painters do not know each other or the renderer: a new kind of
/// block is a painter added to <see cref="PageBlockPainters.All"/>.</summary>
public interface IPageBlockPainter
{
    bool CanPaint(PageBlock block);

    /// <summary>Draws <paramref name="block"/> at <paramref name="bounds"/> (its place on the paper, in world mm).</summary>
    void Paint(BlockPaintContext context, PageBlock block, Rect2 bounds);
}

/// <summary>The painters of the page blocks, and the one call that draws a template's blocks onto a page.</summary>
public static class PageBlockPainters
{
    public static IReadOnlyList<IPageBlockPainter> All { get; } = [new CellBlockPainter(), new TableBlockPainter()];

    /// <summary>Draws every block of <paramref name="template"/>, in order. A block no painter knows is skipped, never an error.</summary>
    public static void PaintAll(BlockPaintContext context, SheetTemplate template)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(template);
        foreach (var block in template.EffectiveBlocks)
        {
            var bounds = template.BoundsOf(block);
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                continue;
            }

            All.FirstOrDefault(p => p.CanPaint(block))?.Paint(context, block, bounds);
        }
    }
}
