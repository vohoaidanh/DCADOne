// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PlotFrames;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// ADR 0022: a thing with drawn elements (a plot frame, a title block) as a host of the drawing kit. Its items are the elements, by their
/// own ids; its rules: what is drawn stays in <see cref="Area"/>, a read-only session takes nothing, and only the kinds there are elements
/// for are offered (line, polyline, rectangle, circle, arc, text). Every edit the kit asks for becomes one named edit of the session, so Undo is the session's.
/// A locked element (<see cref="FrameElement.Locked"/>) is a locked item: picked, never changed, until it is unlocked.
/// A host with more on its drawing (a plot frame's title blocks) adds items of its own (<see cref="OwnItems"/>) and answers for them.
/// </summary>
public class ElementDrawing<T> : IDrawingTarget
    where T : class
{
    private static readonly IReadOnlyList<string> ElementTools = [DrawTools.Line, DrawTools.Polyline, DrawTools.Rectangle, DrawTools.Circle, DrawTools.Arc, DrawTools.Text];

    private readonly Func<T, Rect2> _area;
    private T? _shown;
    private IReadOnlyList<DrawingItem> _items = [];

    public ElementDrawing(EditSession<T> session, ElementList<T> elements, Func<T, Rect2> area)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Elements = elements ?? throw new ArgumentNullException(nameof(elements));
        _area = area ?? throw new ArgumentNullException(nameof(area));
    }

    public EditSession<T> Session { get; }

    public ElementList<T> Elements { get; }

    /// <summary>1 mm, 0.25 mm with Alt: the steps of a frame's lines and texts.</summary>
    public SnapGrid Grid { get; } = new(1, 0.25);

    public IReadOnlyList<DrawingItem> Items
    {
        get
        {
            var state = Session.State;
            if (!ReferenceEquals(state, _shown))
            {
                _shown = state;
                _items = Build(state);
            }

            return _items;
        }
    }

    public Rect2? Area => _area(Session.State);

    public IReadOnlyList<string> Tools => Session.IsReadOnly ? [] : ElementTools;

    /// <summary>The kit's tool, or one of the host's own (a title block in hand).</summary>
    public virtual IDrawTool? CreateTool(string id) => Tools.Contains(id) ? DrawTools.Create(id, Grid) : null;

    public DrawingReview Review(DrawingEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (Session.IsReadOnly)
        {
            return DrawingReview.Refuse(PlotFrameStrings.ReadOnlyFrame);
        }

        var area = _area(Session.State);
        var elementIds = Elements.Of(Session.State).Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var outside = DrawingEdits.Preview(Items, edit)
            .Any(i => (i.Id.Length == 0 || elementIds.Contains(i.Id)) && PrimitiveGeometry.PointsOf(i.Shape).Any(p => !area.Contains(p)));
        return outside ? DrawingReview.Refuse(PlotFrameStrings.OutsidePaper) : ReviewOwn(edit);
    }

    public IReadOnlyList<string> Apply(DrawingEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var state = Session.State;
        var elements = Elements.Of(state);
        switch (edit)
        {
            case AddShapes add:
                var taken = Ids(elements);
                return Add(edit.Description, [.. add.Shapes.Select(s => FrameShapes.Make(s, ElementIds.Next(elements, taken))).OfType<FrameElement>()]);
            case DuplicateItems copy:
                var used = Ids(elements);
                var originals = elements.Where(e => copy.Ids.Contains(e.Id)).ToList();
                return Add(edit.Description, [.. copy.Offsets.SelectMany(by => originals.Select(e => FrameShapes.Move(e, by) with { Id = ElementIds.Next(elements, used) }))]);
            case MoveItems move:
                var moved = elements.Where(e => move.Ids.Contains(e.Id)).ToDictionary(e => e.Id, e => FrameShapes.Move(e, move.By), StringComparer.Ordinal);
                Commit(edit.Description, moved.Count > 0 ? Elements.Change(edit.Description, moved) : null, OwnEdit(edit));
                return [];
            case MoveEach each:
                var aligned = elements.Where(e => each.By.ContainsKey(e.Id)).ToDictionary(e => e.Id, e => FrameShapes.Move(e, each.By[e.Id]), StringComparer.Ordinal);
                Commit(edit.Description, aligned.Count > 0 ? Elements.Change(edit.Description, aligned) : null, OwnEdit(edit));
                return [];
            case ReorderItems order when elements.Any(e => order.Ids.Contains(e.Id)):
                Session.Apply(Elements.Reorder(edit.Description, order.Ids, order.ToFront));
                return [];
            case LockItems locks:
                Change(edit.Description, elements.Where(e => locks.Ids.Contains(e.Id) && e.Locked != locks.Locked).ToDictionary(e => e.Id, e => e with { Locked = locks.Locked }, StringComparer.Ordinal));
                return [];
            case ReplaceShapes replace:
                Change(edit.Description, elements.Where(e => replace.Shapes.ContainsKey(e.Id)).ToDictionary(e => e.Id, e => FrameShapes.Reshape(e, replace.Shapes[e.Id]), StringComparer.Ordinal));
                return [];
            case DeleteItems delete:
                Commit(edit.Description, Elements.Delete(edit.Description, delete.Ids), OwnEdit(edit));
                return [];
            default:
                return [];
        }
    }

    /// <summary>The corners and edge middles of the area (the paper, the title block's box) and the host's own (<see cref="OwnSnapPoints"/>).</summary>
    public IEnumerable<ObjectSnapPoint> SnapPoints(Rect2 region)
    {
        var state = Session.State;
        return ObjectSnaps.Border(_area(state)).Concat(OwnSnapPoints(state));
    }

    /// <summary>An element is reshaped by its grips; a host's own item only when the host says so.</summary>
    public virtual bool CanReshape(DrawingItem item) => true;

    /// <summary>Snap points of the host's own (a plot frame's drawing area), beside the area's.</summary>
    protected virtual IEnumerable<ObjectSnapPoint> OwnSnapPoints(T state) => [];

    /// <summary>Items of the host's own (drawn under the elements), with ids no element has.</summary>
    protected virtual IEnumerable<DrawingItem> OwnItems(T state) => [];

    /// <summary>The host's rules for its own items; the elements are on the area already.</summary>
    protected virtual DrawingReview ReviewOwn(DrawingEdit edit) => DrawingReview.Accept(edit);

    /// <summary>What a move or a delete does to the host's own items, made in the same step as what it does to the elements; null for nothing.</summary>
    protected virtual IEdit<T>? OwnEdit(DrawingEdit edit) => null;

    private static HashSet<string> Ids(IEnumerable<FrameElement> elements) => new(elements.Select(e => e.Id), StringComparer.Ordinal);

    private List<DrawingItem> Build(T state)
    {
        var items = OwnItems(state).ToList();
        foreach (var element in Elements.Of(state))
        {
            if (FrameShapes.Of(element) is { } shape)
            {
                var access = Session.IsReadOnly || element.Locked ? DrawingItemAccess.Locked : DrawingItemAccess.Editable;
                items.Add(new DrawingItem(element.Id, shape, access));
            }
        }

        return items;
    }

    private List<string> Add(string description, IReadOnlyList<FrameElement> made) =>
        made.Count > 0 && Session.Apply(Elements.Add(description, made)) ? [.. made.Select(e => e.Id)] : [];

    /// <summary>One undo step of the elements' change and the host's own.</summary>
    private void Commit(string description, IEdit<T>? elements, IEdit<T>? own)
    {
        if ((elements, own) is ({ } both, { } second))
        {
            Session.Apply(new Edit<T>(description, s => second.Apply(both.Apply(s))));
        }
        else if ((elements ?? own) is { } one)
        {
            Session.Apply(one);
        }
    }

    private void Change(string description, Dictionary<string, FrameElement> changed)
    {
        if (changed.Count > 0)
        {
            Session.Apply(Elements.Change(description, changed));
        }
    }
}

/// <summary>The ids of new elements.</summary>
public static class ElementIds
{
    /// <summary>A new element id neither the elements nor <paramref name="taken"/> have: <c>e1</c>, <c>e2</c> ... (it is added to taken).</summary>
    public static string Next(IReadOnlyCollection<FrameElement> elements, ISet<string> taken)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(taken);
        for (var n = elements.Count + 1; ; n++)
        {
            var id = "e" + n.ToString(CultureInfo.InvariantCulture);
            if (taken.Add(id))
            {
                return id;
            }
        }
    }
}
