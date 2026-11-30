// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing.Tests;

/// <summary>
/// ADR 0022 D2a': each host brings its own rules through <see cref="IDrawingTarget"/> and the kit stays the same - an area points stay
/// in, edits reviewed (refused with a reason, or changed), locked and fixed items, the host's own tools and keys, the host's own objects
/// moved by id, and the host's spatial index for picking. Every host here is a stand-in for a real one (title block, symbol, frame,
/// formboard).
/// </summary>
public sealed class HostRulesTests
{
    private const double Near = 0.5;
    private const string Outside = "Outside the title block";

    private static LinePrimitive Line(double x1, double y1, double x2, double y2) => new(new Point2(x1, y1), new Point2(x2, y2));

    /// <summary>A title block: everything stays inside its 100 x 50 box.</summary>
    private sealed class BoxedHost(params Primitive[] shapes) : DrawingList(null, shapes), IDrawingTarget
    {
        public static readonly Rect2 Box = new(0, 0, 100, 50);

        public int Applied { get; private set; }

        public Rect2? Area => Box;

        public DrawingReview Review(DrawingEdit edit)
        {
            var after = DrawingEdits.Preview(Items, edit);
            return after.All(i => PrimitiveGeometry.Bounds(i.Shape) is not { } b || (Box.Contains(new Point2(b.MinX, b.MinY)) && Box.Contains(new Point2(b.MaxX, b.MaxY))))
                ? DrawingReview.Accept(edit)
                : DrawingReview.Refuse(Outside);
        }

        public override IReadOnlyList<string> Apply(DrawingEdit edit)
        {
            Applied++;
            return base.Apply(edit);
        }
    }

    [Fact]
    public void PointsStayInTheHostsArea()
    {
        var host = new BoxedHost();
        var drawing = new DrawingController(host);
        drawing.SetTool(DrawTools.Line);

        drawing.Press(new Point2(10, 10), ToolModifiers.None, Near);
        drawing.Press(new Point2(150, 10), ToolModifiers.None, Near);

        Assert.Equal(Line(10, 10, 100, 10), Assert.Single(host.Shapes));
    }

    [Fact]
    public void AnEditTheHostRefuses_IsNotMade_AndTheReasonIsShown_AlreadyWhileDragging()
    {
        var host = new BoxedHost(Line(80, 10, 95, 10));
        var drawing = new DrawingController(host);

        drawing.Press(new Point2(90, 10), ToolModifiers.None, Near);
        drawing.Move(new Point2(92.5, 10), ToolModifiers.None);
        Assert.False(drawing.DragRefused);
        drawing.Move(new Point2(100, 10), ToolModifiers.None); // the line's end would be at 105
        Assert.True(drawing.DragRefused);
        Assert.Equal(Outside, drawing.Note);
        drawing.Release(new Point2(100, 10), ToolModifiers.None);

        Assert.Equal(0, host.Applied);
        Assert.Equal(Line(80, 10, 95, 10), Assert.Single(host.Shapes));
        Assert.Equal(Outside, drawing.Note);

        drawing.Escape();
        Assert.Empty(drawing.Note); // the next gesture clears it
    }

    /// <summary>A frame with a read-only standard block (locked) and a background (fixed).</summary>
    private sealed class LockedHost : DrawingList
    {
        public LockedHost()
            : base(null, Line(0, 0, 10, 0), Line(0, 10, 10, 10), Line(0, 20, 10, 20))
        {
            Items = [Items[0] with { Access = DrawingItemAccess.Locked }, Items[1] with { Access = DrawingItemAccess.Fixed }, Items[2]];
        }
    }

    [Fact]
    public void ALockedItem_IsSelectedButNeverChanged_AndAFixedOneIsNeverPicked()
    {
        var host = new LockedHost();
        var drawing = new DrawingController(host);

        drawing.Press(new Point2(5, 0), ToolModifiers.None, Near);
        drawing.Release(new Point2(5, 0), ToolModifiers.None);
        Assert.Equal(["s1"], drawing.Selection);
        Assert.Empty(drawing.Editable);
        drawing.Delete();
        drawing.Nudge(new Point2(1.25, 0));
        Assert.Equal(DrawingStrings.NoteLocked, drawing.Note);
        Assert.Equal(3, host.Items.Count);
        Assert.Equal(Line(0, 0, 10, 0), host.Shapes[0]);

        drawing.Press(new Point2(5, 10), ToolModifiers.None, Near);
        drawing.Release(new Point2(5, 10), ToolModifiers.None);
        Assert.Empty(drawing.Selection); // the background is not picked

        drawing.SelectAll();
        Assert.Equal(["s1", "s3"], drawing.Selection.Order());
        drawing.Delete(); // only what may be changed goes
        Assert.Equal(["s1", "s2"], host.Items.Select(i => i.Id));
    }

    /// <summary>A symbol: its own pin tool on N, lines only, no circles.</summary>
    private sealed class SymbolHost : DrawingList, IDrawingTarget
    {
        public const string Pin = "pin";

        public IReadOnlyList<string> Tools => [DrawTools.Line, Pin];

        public IDrawTool? CreateTool(string id) => id switch
        {
            Pin => new PinTool(),
            DrawTools.Line => DrawTools.Create(id, Grid),
            _ => null,
        };

        public string? ToolForKey(char key) => char.ToUpperInvariant(key) switch
        {
            'N' => Pin,
            'L' => DrawTools.Line,
            _ => null,
        };
    }

    /// <summary>A host's own tool: one press puts a 5 mm pin stub.</summary>
    private sealed class PinTool : IDrawTool
    {
        public string Id => SymbolHost.Pin;

        public string Prompt => "Pick where the pin goes";

        public IReadOnlyList<IReadOnlyList<Point2>> Preview => [];

        public bool IsBusy => false;

        public ToolResult? Press(Point2 at, ToolModifiers modifiers) => new(new LinePrimitive(at, at + new Point2(5, 0)), "pin");

        public void Hover(Point2 at, ToolModifiers modifiers)
        {
        }

        public ToolResult? Key(ToolKey key) => null;

        public void Cancel()
        {
        }
    }

    [Fact]
    public void AHost_OffersItsOwnTools_OnItsOwnKeys_AndRefusesTheRest()
    {
        var host = new SymbolHost();
        var drawing = new DrawingController(host);

        Assert.False(drawing.KeyTool('C'));
        Assert.False(drawing.SetTool(DrawTools.Circle));
        Assert.Null(drawing.Tool);

        Assert.True(drawing.KeyTool('n'));
        Assert.Equal(SymbolHost.Pin, drawing.Tool?.Id);
        drawing.Press(new Point2(10, 10), ToolModifiers.None, Near);

        Assert.Equal(Line(10, 10, 15, 10), Assert.Single(host.Shapes));
    }

    /// <summary>
    /// A plot frame: a title block placement is the host's own object, shown by its outline; it moves on a 10 mm step (the host changes
    /// the edit), may not be copied, and the host spatially filters what it is asked about.
    /// </summary>
    private sealed class FrameHost : IDrawingTarget
    {
        private IReadOnlyList<DrawingItem> _items = [];
        private Point2 _placement = new(100, 0);

        public FrameHost() => Show();

        public Point2 Placement => _placement;

        public int Asked { get; private set; }

        public IReadOnlyList<DrawingItem> Items => _items;

        public SnapGrid Grid => SnapGrid.Default;

        public IEnumerable<DrawingItem> Candidates(Rect2 region)
        {
            Asked++;
            return Items.Where(i => PrimitiveGeometry.Bounds(i.Shape) is { } b && b.Intersects(region));
        }

        public DrawingReview Review(DrawingEdit edit) => edit switch
        {
            MoveItems move => DrawingReview.Accept(move with { By = new Point2(Math.Round(move.By.X / 10) * 10, Math.Round(move.By.Y / 10) * 10) }),
            DuplicateItems => DrawingReview.Refuse("A frame has one title block of this kind"),
            _ => DrawingReview.Accept(edit),
        };

        public IReadOnlyList<string> Apply(DrawingEdit edit)
        {
            if (edit is MoveItems move && move.Ids.Contains("placement:1"))
            {
                _placement += move.By;
                Show();
            }

            return [];
        }

        private void Show() => _items = [new("placement:1", new RectanglePrimitive(_placement, _placement + new Point2(50, 20)))];
    }

    [Fact]
    public void AHostsOwnObject_IsPickedAndMovedById_ByTheEditTheHostChanged()
    {
        var host = new FrameHost();
        var drawing = new DrawingController(host);

        drawing.Press(new Point2(100, 10), ToolModifiers.None, Near);
        Assert.Equal(["placement:1"], drawing.Selection);
        drawing.Move(new Point2(107.5, 10), ToolModifiers.None);
        drawing.Release(new Point2(107.5, 10), ToolModifiers.None);

        Assert.Equal(new Point2(110, 0), host.Placement); // 7.5 mm asked, 10 mm made
        Assert.Equal(["placement:1"], drawing.Selection);
        Assert.True(host.Asked > 0); // picked through the host's own filter

        drawing.Duplicate(new Point2(10, 0));
        Assert.Equal("A frame has one title block of this kind", drawing.Note);
    }

    /// <summary>A host whose first item is moved but never reshaped (a placed block of fixed size).</summary>
    private sealed class FixedSizeHost() : DrawingList(null, new RectanglePrimitive(Point2.Origin, new Point2(20, 10)), Line(0, 30, 10, 30)), IDrawingTarget
    {
        public bool CanReshape(DrawingItem item) => item.Id != "s1";
    }

    [Fact]
    public void AHost_SaysWhichItemsHaveGrips_AndAPressOnTheirCornerPicksInsteadOfReshaping()
    {
        var host = new FixedSizeHost();
        var drawing = new DrawingController(host);
        drawing.SelectAll();

        Assert.Equal([new Point2(0, 30), new Point2(10, 30)], drawing.Grips);
        drawing.Press(new Point2(20, 10), ToolModifiers.None, Near);
        drawing.Move(new Point2(25, 15), ToolModifiers.None);
        drawing.Release(new Point2(25, 15), ToolModifiers.None);

        Assert.Equal(new RectanglePrimitive(new Point2(5, 5), new Point2(25, 15)), host.Shapes[0]); // moved with the selection, not reshaped
    }
}
