// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;

namespace Dcad.Modules.Library.PlotFrames.Editing;

/// <summary>
/// ADR 0022 D2b: the plot frame as a host of the drawing kit - the first one. Its items are the frame's elements (by their own ids) and
/// its title block placements (locked: a title block is edited in its own editor, CR-35 step 7). Its rules: what is drawn stays on the
/// paper, a read-only frame takes nothing, and only the kinds the frame has elements for are offered (line, rectangle, text). Every
/// edit the kit asks for becomes one named <see cref="IFrameEdit"/> of the <see cref="FrameEditSession"/>, so Undo is the session's.
/// </summary>
public sealed class FrameDrawing : IDrawingTarget
{
    /// <summary>Title block placements are named <c>titleblock:&lt;index&gt;</c>, so they never meet an element's id.</summary>
    public const string PlacementPrefix = "titleblock:";

    private static readonly IReadOnlyList<string> FrameTools = [DrawTools.Line, DrawTools.Rectangle, DrawTools.Text];

    private readonly FrameEditSession _session;
    private PlotFrame? _shown;
    private IReadOnlyList<DrawingItem> _items = [];

    public FrameDrawing(FrameEditSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    /// <summary>1 mm, 0.25 mm with Alt: the steps of a frame's lines and texts.</summary>
    public SnapGrid Grid { get; } = new(1, 0.25);

    public IReadOnlyList<DrawingItem> Items
    {
        get
        {
            var frame = _session.State;
            if (!ReferenceEquals(frame, _shown))
            {
                _shown = frame;
                _items = Build(frame, _session.IsReadOnly);
            }

            return _items;
        }
    }

    public Rect2? Area => new Rect2(0, 0, _session.State.Format.WidthMm, _session.State.Format.HeightMm);

    public IReadOnlyList<string> Tools => _session.IsReadOnly ? [] : FrameTools;

    public DrawingReview Review(DrawingEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (_session.IsReadOnly)
        {
            return DrawingReview.Refuse(PlotFrameStrings.ReadOnlyFrame);
        }

        var paper = Area!.Value;
        var outside = DrawingEdits.Preview(Items, edit).Any(i => !IsPlacement(i.Id) && PrimitiveGeometry.PointsOf(i.Shape).Any(p => !paper.Contains(p)));
        return outside ? DrawingReview.Refuse(PlotFrameStrings.OutsidePaper) : DrawingReview.Accept(edit);
    }

    public IReadOnlyList<string> Apply(DrawingEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var frame = _session.State;
        switch (edit)
        {
            case AddShapes add:
                var taken = Ids(frame);
                return Add(edit.Description, [.. add.Shapes.Select(s => FrameShapes.Make(s, NextId(frame, taken))).OfType<FrameElement>()]);
            case DuplicateItems copy:
                var used = Ids(frame);
                return Add(edit.Description, [.. frame.Elements.Where(e => copy.Ids.Contains(e.Id)).Select(e => FrameShapes.Move(e, copy.By) with { Id = NextId(frame, used) })]);
            case MoveItems move:
                Change(edit.Description, frame.Elements.Where(e => move.Ids.Contains(e.Id)).ToDictionary(e => e.Id, e => FrameShapes.Move(e, move.By), StringComparer.Ordinal));
                return [];
            case ReplaceShapes replace:
                Change(edit.Description, frame.Elements.Where(e => replace.Shapes.ContainsKey(e.Id)).ToDictionary(e => e.Id, e => FrameShapes.Reshape(e, replace.Shapes[e.Id]), StringComparer.Ordinal));
                return [];
            case DeleteItems delete:
                _session.Apply(FrameEdits.DeleteElements(edit.Description, delete.Ids));
                return [];
            default:
                return [];
        }
    }

    /// <summary>The id is a title block placement's, not an element's.</summary>
    public static bool IsPlacement(string id) => id is not null && id.StartsWith(PlacementPrefix, StringComparison.Ordinal);

    /// <summary>A new element id neither the frame nor <paramref name="taken"/> has: <c>e1</c>, <c>e2</c> ... (it is added to taken).</summary>
    public static string NextId(PlotFrame frame, ISet<string> taken)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(taken);
        for (var n = frame.Elements.Count + 1; ; n++)
        {
            var id = "e" + n.ToString(CultureInfo.InvariantCulture);
            if (taken.Add(id))
            {
                return id;
            }
        }
    }

    private static HashSet<string> Ids(PlotFrame frame) => new(frame.Elements.Select(e => e.Id), StringComparer.Ordinal);

    private static List<DrawingItem> Build(PlotFrame frame, bool readOnly)
    {
        var access = readOnly ? DrawingItemAccess.Locked : DrawingItemAccess.Editable;
        var items = new List<DrawingItem>();
        for (var i = 0; i < frame.TitleBlocks.Count; i++)
        {
            var box = frame.BoundsOf(frame.TitleBlocks[i]);
            var outline = new RectanglePrimitive(new Point2(box.MinX, box.MinY), new Point2(box.MaxX, box.MaxY));
            items.Add(new DrawingItem(PlacementPrefix + i.ToString(CultureInfo.InvariantCulture), outline, DrawingItemAccess.Locked));
        }

        foreach (var element in frame.Elements)
        {
            if (FrameShapes.Of(element) is { } shape)
            {
                items.Add(new DrawingItem(element.Id, shape, access));
            }
        }

        return items;
    }

    private List<string> Add(string description, IReadOnlyList<FrameElement> made) =>
        made.Count > 0 && _session.Apply(FrameEdits.AddElements(description, made)) ? [.. made.Select(e => e.Id)] : [];

    private void Change(string description, Dictionary<string, FrameElement> changed)
    {
        if (changed.Count > 0)
        {
            _session.Apply(FrameEdits.ChangeElements(description, changed));
        }
    }
}
