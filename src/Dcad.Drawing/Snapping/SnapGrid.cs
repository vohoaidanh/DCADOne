// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Drawing;

/// <summary>
/// ADR 0022: the grid a host's drawing snaps to - its step, and the finer step Alt gives. A symbol snaps at 1.25 mm (the default, the
/// component editor's), a title block may at 0.5 mm, a formboard at 5 mm: the step is the host's, never a constant of a tool.
/// </summary>
public sealed record SnapGrid(double Step, double FineStep)
{
    public static SnapGrid Default { get; } = new(DrawSnap.GraphicStep, DrawSnap.FineStep);

    /// <summary>The grid point nearest to <paramref name="at"/> (Alt: the fine step); an object snap point (<see cref="ToolModifiers.Snapped"/>) as it is.</summary>
    public Point2 Snap(Point2 at, ToolModifiers modifiers) =>
        modifiers.HasFlag(ToolModifiers.Snapped) ? at : DrawSnap.Snap(at, modifiers.HasFlag(ToolModifiers.Alt) ? FineStep : Step);
}
