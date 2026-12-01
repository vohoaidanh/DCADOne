// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Library;

namespace Dcad.Drawing;

/// <summary>What the controller may do with an item; the host decides it per item.</summary>
public enum DrawingItemAccess
{
    /// <summary>Picked, moved, turned, deleted like any shape.</summary>
    Editable,

    /// <summary>Picked (to show its properties) but never changed by the controller: a standard block shown read-only.</summary>
    Locked,

    /// <summary>Shown only: never picked, never in a window (a background, a guide).</summary>
    Fixed,
}

/// <summary>
/// ADR 0022: one thing in a host's drawing as the controller sees it - a free shape, or one of the host's own objects (a pin, a title
/// block placement, a connector) shown by a shape the controller picks and moves. <paramref name="Id"/> is stable across changes; the
/// host maps it back to its object. Whatever else an item carries (a colour role, a text expression, a layer) stays with the host.
/// </summary>
public sealed record DrawingItem(string Id, Primitive Shape, DrawingItemAccess Access = DrawingItemAccess.Editable)
{
    public bool IsPickable => Access != DrawingItemAccess.Fixed;

    public bool IsEditable => Access == DrawingItemAccess.Editable;
}

/// <summary>
/// A host that keeps a plain list of shapes (and the tests): ids <c>s1</c>, <c>s2</c> ... given in order, no rules, no undo. A host
/// with a document of its own implements <see cref="IDrawingTarget"/> itself.
/// </summary>
public class DrawingList : IDrawingTarget
{
    private int _next;

    public DrawingList(SnapGrid? grid = null, params Primitive[] shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        Grid = grid ?? SnapGrid.Default;
        Items = [.. shapes.Select(NewItem)];
    }

    public IReadOnlyList<DrawingItem> Items { get; protected set; }

    public SnapGrid Grid { get; }

    public IReadOnlyList<Primitive> Shapes => [.. Items.Select(i => i.Shape)];

    public virtual IReadOnlyList<string> Apply(DrawingEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var before = Items.Count;
        Items = DrawingEdits.Apply(Items, edit, NewItem);
        return edit is AddShapes or DuplicateItems ? [.. Items.Skip(before).Select(i => i.Id)] : [];
    }

    private DrawingItem NewItem(Primitive shape) => new("s" + (++_next).ToString(CultureInfo.InvariantCulture), shape);
}

/// <summary>What an edit does to a list of items - for a host that keeps one, and for a host's review that looks at the result first.</summary>
public static class DrawingEdits
{
    /// <summary>The items after <paramref name="edit"/>; new items (added shapes, copies) are made by <paramref name="make"/>, on top.</summary>
    public static IReadOnlyList<DrawingItem> Apply(IReadOnlyList<DrawingItem> items, DrawingEdit edit, Func<Primitive, DrawingItem> make)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentNullException.ThrowIfNull(make);
        return edit switch
        {
            AddShapes add => [.. items, .. add.Shapes.Select(make)],
            DuplicateItems copy => [.. items, .. copy.Offsets.SelectMany(by => items.Where(i => copy.Ids.Contains(i.Id)).Select(i => make(PrimitiveGeometry.Move(i.Shape, by))))],
            MoveItems move => [.. items.Select(i => move.Ids.Contains(i.Id) ? i with { Shape = PrimitiveGeometry.Move(i.Shape, move.By) } : i)],
            MoveEach each => [.. items.Select(i => each.By.TryGetValue(i.Id, out var by) ? i with { Shape = PrimitiveGeometry.Move(i.Shape, by) } : i)],
            ReorderItems order => order.ToFront
                ? [.. items.Where(i => !order.Ids.Contains(i.Id)), .. items.Where(i => order.Ids.Contains(i.Id))]
                : [.. items.Where(i => order.Ids.Contains(i.Id)), .. items.Where(i => !order.Ids.Contains(i.Id))],
            LockItems locks => [.. items.Select(i => locks.Ids.Contains(i.Id) && i.IsPickable
                ? i with { Access = locks.Locked ? DrawingItemAccess.Locked : DrawingItemAccess.Editable }
                : i)],
            ReplaceShapes replace => [.. items.Select(i => replace.Shapes.TryGetValue(i.Id, out var with) ? i with { Shape = with } : i)],
            DeleteItems delete => [.. items.Where(i => !delete.Ids.Contains(i.Id))],
            _ => items,
        };
    }

    /// <summary>The items as they would be after <paramref name="edit"/>; new items have no id yet.</summary>
    public static IReadOnlyList<DrawingItem> Preview(IReadOnlyList<DrawingItem> items, DrawingEdit edit) =>
        Apply(items, edit, shape => new DrawingItem(string.Empty, shape));
}
