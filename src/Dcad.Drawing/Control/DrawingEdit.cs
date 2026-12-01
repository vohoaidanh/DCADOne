// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing;

/// <summary>
/// ADR 0022: one change the drawing controller asks of its host, named for Undo. Items are named by their stable
/// <see cref="DrawingItem.Id"/>, never by a position, so a selection survives an undo or a change made elsewhere. What the change means -
/// which document, which undo step, how a pin or a title block placement moves - is the host's (<see cref="IDrawingTarget.Apply"/>).
/// </summary>
public abstract record DrawingEdit(string Description);

/// <summary>New shapes, drawn on top; the host gives them their ids.</summary>
public sealed record AddShapes(IReadOnlyList<Primitive> Shapes, string Description) : DrawingEdit(Description);

/// <summary>Items moved by one offset.</summary>
public sealed record MoveItems(IReadOnlySet<string> Ids, Point2 By, string Description) : DrawingEdit(Description);

/// <summary>Items whose shape changes in place (turned, mirrored); the host maps the new shape onto its own object.</summary>
public sealed record ReplaceShapes(IReadOnlyDictionary<string, Primitive> Shapes, string Description) : DrawingEdit(Description);

/// <summary>Items taken away.</summary>
public sealed record DeleteItems(IReadOnlySet<string> Ids, string Description) : DrawingEdit(Description);

/// <summary>Copies of items, moved by an offset; the host decides what copying one of its objects means and gives the copies ids.
/// <paramref name="Count"/> &gt; 1 makes that many copies, each a step further (copy with a step: the rows of a table).</summary>
public sealed record DuplicateItems(IReadOnlySet<string> Ids, Point2 By, string Description, int Count = 1) : DrawingEdit(Description)
{
    /// <summary>Where each set of copies goes: <c>By</c>, <c>2 By</c> ... <c>Count By</c>.</summary>
    public IReadOnlyList<Point2> Offsets => [.. Enumerable.Range(1, Math.Max(1, Count)).Select(k => new Point2(By.X * k, By.Y * k))];
}

/// <summary>Items moved each by its own offset, in one step (align).</summary>
public sealed record MoveEach(IReadOnlyDictionary<string, Point2> By, string Description) : DrawingEdit(Description);

/// <summary>Items drawn over the others (<paramref name="ToFront"/>) or under them, in the order they have among themselves.</summary>
public sealed record ReorderItems(IReadOnlySet<string> Ids, bool ToFront, string Description) : DrawingEdit(Description);

/// <summary>Items locked against change (still picked, never moved, reshaped or deleted), or unlocked.</summary>
public sealed record LockItems(IReadOnlySet<string> Ids, bool Locked, string Description) : DrawingEdit(Description);

/// <summary>Where <see cref="DrawingController.Align"/> puts the boxes of the selected items: on an edge or the middle of the selection box.</summary>
public enum DrawingAlign
{
    Left,
    CentreX,
    Right,
    Bottom,
    CentreY,
    Top,
}

/// <summary>
/// What the host says of an edit before it is made: accepted (as asked, or changed - an offset kept on its own grid), or refused with
/// a reason the controller shows (<see cref="DrawingController.Note"/>). The controller asks for every edit, and for a drag while it
/// is shown, so the view can mark a move the host would refuse.
/// </summary>
public sealed record DrawingReview(DrawingEdit? Edit, string? Reason)
{
    public bool IsRefused => Edit is null;

    public static DrawingReview Accept(DrawingEdit edit) => new(edit ?? throw new ArgumentNullException(nameof(edit)), null);

    public static DrawingReview Refuse(string reason) => new(null, reason ?? throw new ArgumentNullException(nameof(reason)));
}

/// <summary>
/// ADR 0022: what the drawing controller needs of the drawing it works on - a symbol, a title block, a plot frame, a formboard. The
/// host keeps its own document, rules, objects and undo; the controller reads the items and asks for named changes. Only
/// <see cref="Items"/>, <see cref="Grid"/> and <see cref="Apply"/> must be written; every other member has a default that a host
/// with rules of its own replaces.
/// </summary>
public interface IDrawingTarget
{
    /// <summary>What can be seen and picked, in drawing order (the last is on top). A new list whenever the drawing changes.</summary>
    IReadOnlyList<DrawingItem> Items { get; }

    /// <summary>The grid the drawing snaps to.</summary>
    SnapGrid Grid { get; }

    /// <summary>Where points may be put (the paper, a title block's box); null = anywhere. Pointer positions are kept inside it.</summary>
    Rect2? Area => null;

    /// <summary>The tools this host offers, by id - the kit's (<see cref="DrawTools.Ids"/>) and its own.</summary>
    IReadOnlyList<string> Tools => DrawTools.Ids;

    /// <summary>Makes a tool the host offers; a host's own tool (a pin, a dimension) is made here, the kit's tools by default.</summary>
    IDrawTool? CreateTool(string id) => Tools.Contains(id) ? DrawTools.Create(id, Grid) : null;

    /// <summary>The tool a letter arms on this host's canvas, if any.</summary>
    string? ToolForKey(char key) => DrawTools.FromKey(key) is { } id && Tools.Contains(id) ? id : null;

    /// <summary>The item may be reshaped by its grips (a host's own object - a title block placement - may say no).</summary>
    bool CanReshape(DrawingItem item) => true;

    /// <summary>The items that may be near <paramref name="region"/> (a host with many items answers from its spatial index).</summary>
    IEnumerable<DrawingItem> Candidates(Rect2 region) => Items;

    /// <summary>The host's own snap points in or near <paramref name="region"/> - the corners and edge middles of its paper or drawing area -
    /// beside the ends, middles, centres and crossings of the items (<see cref="ObjectSnaps"/>). None by default.</summary>
    IEnumerable<ObjectSnapPoint> SnapPoints(Rect2 region) => [];

    /// <summary>The host's rules: accept the edit, change it, or refuse it with a reason. Asked before every <see cref="Apply"/>.</summary>
    DrawingReview Review(DrawingEdit edit) => DrawingReview.Accept(edit);

    /// <summary>Makes an accepted edit one undo step of the host's document; returns the ids of the items it added (empty otherwise).</summary>
    IReadOnlyList<string> Apply(DrawingEdit edit);
}
