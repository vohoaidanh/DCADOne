// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing;

/// <summary>
/// ADR 0022: one change the drawing controller asks of its host, named for Undo. Shapes are named by their index in
/// <see cref="IDrawingTarget.Shapes"/>. What the change means - which document, which undo step - is the host's
/// (<see cref="IDrawingTarget.Apply"/>); <see cref="DrawingEdits.Apply"/> does it for a host that keeps a plain list.
/// </summary>
public abstract record DrawingEdit(string Description);

/// <summary>New shapes, drawn on top.</summary>
public sealed record AddShapes(IReadOnlyList<Primitive> Shapes, string Description) : DrawingEdit(Description);

/// <summary>Shapes moved by one offset.</summary>
public sealed record MoveShapes(IReadOnlySet<int> Indexes, Point2 By, string Description) : DrawingEdit(Description);

/// <summary>Shapes replaced in place (turned, mirrored, restyled).</summary>
public sealed record ReplaceShapes(IReadOnlyDictionary<int, Primitive> Shapes, string Description) : DrawingEdit(Description);

/// <summary>Shapes taken away.</summary>
public sealed record DeleteShapes(IReadOnlySet<int> Indexes, string Description) : DrawingEdit(Description);

/// <summary>
/// ADR 0022: what the drawing controller needs of the drawing it works on - a symbol, a title block, a plot frame, a formboard. The
/// host keeps its own document, rules and undo; the controller only reads the shapes and asks for named changes.
/// </summary>
public interface IDrawingTarget
{
    /// <summary>The shapes there are, in drawing order (the last is on top).</summary>
    IReadOnlyList<Primitive> Shapes { get; }

    /// <summary>The grid the drawing snaps to.</summary>
    SnapGrid Grid { get; }

    /// <summary>Makes the change one undo step of the host's document (or refuses it - a read-only drawing).</summary>
    void Apply(DrawingEdit edit);
}

/// <summary>The changes on a plain list of shapes, for a host that keeps one (and for tests).</summary>
public static class DrawingEdits
{
    public static IReadOnlyList<Primitive> Apply(IReadOnlyList<Primitive> shapes, DrawingEdit edit)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        ArgumentNullException.ThrowIfNull(edit);
        return edit switch
        {
            AddShapes add => [.. shapes, .. add.Shapes],
            MoveShapes move => [.. shapes.Select((s, i) => move.Indexes.Contains(i) ? PrimitiveGeometry.Move(s, move.By) : s)],
            ReplaceShapes replace => [.. shapes.Select((s, i) => replace.Shapes.TryGetValue(i, out var with) ? with : s)],
            DeleteShapes delete => [.. shapes.Where((_, i) => !delete.Indexes.Contains(i))],
            _ => shapes,
        };
    }
}
