// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>What a canvas item of the component editor is: a graphic (by index), a connection point (by symbol pin) or a
/// property text (by anchor name). The owner of the render items, so the page renderer highlights a selection.</summary>
public static class ComponentItems
{
    public const string Kind = "part-editor";

    public static EntityRef Primitive(int index) => new(Kind, Guid.Empty, "prim:" + index.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static EntityRef Pin(string symbolPin) => new(Kind, Guid.Empty, "pin:" + symbolPin);

    public static EntityRef Anchor(string name) => new(Kind, Guid.Empty, "anchor:" + name);

    /// <summary>The symbol pin a pin item stands for, else null.</summary>
    public static string? PinOf(EntityRef item) => item.Kind == Kind && item.Sub is { } sub && sub.StartsWith("pin:", StringComparison.Ordinal) ? sub[4..] : null;

    /// <summary>The drawing items some canvas owners stand for (owners of another kind are left out).</summary>
    public static SymbolItems ToItems(IEnumerable<EntityRef> owners)
    {
        ArgumentNullException.ThrowIfNull(owners);
        var primitives = new List<int>();
        var pins = new List<string>();
        var anchors = new List<string>();
        foreach (var owner in owners.Where(o => o.Kind == Kind && o.Sub is not null))
        {
            var sub = owner.Sub!;
            if (sub.StartsWith("prim:", StringComparison.Ordinal) && int.TryParse(sub[5..], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index))
            {
                primitives.Add(index);
            }
            else if (sub.StartsWith("pin:", StringComparison.Ordinal))
            {
                pins.Add(sub[4..]);
            }
            else if (sub.StartsWith("anchor:", StringComparison.Ordinal))
            {
                anchors.Add(sub[7..]);
            }
        }

        return SymbolItems.Of(primitives, pins, anchors);
    }
}

/// <summary>
/// The drawing of one function as the page renderer draws it (CE-03): its graphics as they are, each connection point
/// as a small ring with the part pin beside it (the symbol pin in a second line when it differs, <c>?</c> when no part
/// pin is mapped), each property text with a sample value. Built again on every change; no state.
/// </summary>
public static class ComponentScene
{
    private const double PinRing = 0.5;
    private const double LabelHeight = 2.5;
    private const double SmallLabelHeight = 1.8;

    /// <summary>The sample values property texts show (CE-14).</summary>
    public static string SampleOf(string anchor, Part part) => anchor switch
    {
        SymbolAnchorNames.Tag => "-" + TagPrefixes.For(part) + "1",
        SymbolAnchorNames.Description => part.Description.Length > 0 ? part.Description : "Description",
        SymbolAnchorNames.Part => part.Mpn,
        SymbolAnchorNames.Value => "20 A",
        SymbolAnchorNames.CrossReference => "/3.C4",
        SymbolAnchorNames.Contacts => "13 14",
        _ => anchor,
    };

    public static Scene Build(ComponentFunction? function, Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var items = new List<RenderItem>();
        if (function?.Symbol is not { } symbol)
        {
            return new Scene(items);
        }

        for (var i = 0; i < symbol.Graphics.Count; i++)
        {
            var primitive = symbol.Graphics[i];
            items.Add(new SheetGraphicRenderItem
            {
                Owner = ComponentItems.Primitive(i),
                Bounds = BoundsOf(primitive),
                Graphic = new SheetGraphic { Id = new SheetGraphicId(Guid.Empty), Primitive = primitive },
            });
        }

        foreach (var pin in symbol.Pins)
        {
            var owner = ComponentItems.Pin(pin.Id);
            var at = pin.Position;
            items.Add(new CircleRenderItem { Owner = owner, Center = at, Radius = PinRing, Bounds = Around(at, PinRing * 2) });
            var partPin = function.PartPinOf(pin.Id);
            var label = partPin is { } mapped ? mapped.Pin : "?";
            var offset = LabelOffset(pin.Outward);
            items.Add(Text(owner, at + offset, label, LabelHeight));
            if (partPin is { } shown && shown.Pin != pin.Id)
            {
                items.Add(Text(owner, at + offset + new Point2(0, LabelHeight + 0.6), pin.Id, SmallLabelHeight));
            }
        }

        foreach (var anchor in symbol.Anchors)
        {
            items.Add(new TextRenderItem
            {
                Owner = ComponentItems.Anchor(anchor.Name),
                Position = anchor.Point,
                Text = SampleOf(anchor.Name, part),
                HeightMm = LabelHeight,
                HAlign = anchor.HAlign,
                Bounds = Around(anchor.Point, 6),
            });
        }

        return new Scene(items);
    }

    /// <summary>The world rectangle to fit the view to: the drawing with a margin, a default box when it is empty.</summary>
    public static Rect2 Extent(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        if (scene.Items.Count == 0)
        {
            return new Rect2(-20, -15, 20, 15);
        }

        var bounds = scene.Items.Select(i => i.Bounds).Aggregate((a, b) => a.Union(b));
        const double Margin = 10;
        return new Rect2(bounds.MinX - Margin, bounds.MinY - Margin, bounds.MaxX + Margin, bounds.MaxY + Margin);
    }

    /// <summary>What is under the pointer: a connection point first, then a property text, then the smallest graphic.</summary>
    public static EntityRef? HitTest(Scene scene, Point2 at, double tolerance)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var hits = scene.Index.Query(Around(at, tolerance * 2)).ToList();
        int Rank(RenderItem item) => item.Owner.Sub switch
        {
            { } s when s.StartsWith("pin:", StringComparison.Ordinal) => 0,
            { } s when s.StartsWith("anchor:", StringComparison.Ordinal) => 1,
            _ => 2,
        };
        return hits.Count == 0 ? null : hits.OrderBy(Rank).ThenBy(i => i.Bounds.Width * i.Bounds.Height).First().Owner;
    }

    private static Point2 LabelOffset(Direction outward) => outward switch
    {
        Direction.Left => new Point2(-1.2, -1.2),
        Direction.Right => new Point2(1.2, -1.2),
        Direction.Up => new Point2(1.2, -0.8),
        _ => new Point2(1.2, 2.8),
    };

    private static TextRenderItem Text(EntityRef owner, Point2 at, string text, double height) => new()
    {
        Owner = owner,
        Position = at,
        Text = text,
        HeightMm = height,
        Bounds = new Rect2(at.X, at.Y - height, at.X + (text.Length * height * 0.7), at.Y),
    };

    private static Rect2 Around(Point2 at, double size) => new(at.X - (size / 2), at.Y - (size / 2), at.X + (size / 2), at.Y + (size / 2));

    /// <summary>The box of a primitive (a path: of its sampled points, <see cref="PathGeometry"/>).</summary>
    public static Rect2 BoundsOf(Primitive primitive) => primitive switch
    {
        LinePrimitive l => Rect(l.From, l.To),
        RectanglePrimitive r => Rect(r.Corner1, r.Corner2),
        PolylinePrimitive p when p.Points.Count > 0 => p.Points.Select(x => Rect(x, x)).Aggregate((a, b) => a.Union(b)),
        CirclePrimitive c => new Rect2(c.Center.X - c.Radius, c.Center.Y - c.Radius, c.Center.X + c.Radius, c.Center.Y + c.Radius),
        ArcPrimitive a => new Rect2(a.Center.X - a.Radius, a.Center.Y - a.Radius, a.Center.X + a.Radius, a.Center.Y + a.Radius),
        EllipsePrimitive e => new Rect2(e.Center.X - e.RadiusX, e.Center.Y - e.RadiusY, e.Center.X + e.RadiusX, e.Center.Y + e.RadiusY),
        TextPrimitive t => new Rect2(t.Position.X, t.Position.Y - t.HeightMm, t.Position.X + (t.Text.Length * t.HeightMm * 0.7), t.Position.Y),
        PathPrimitive path when PathGeometry.Sample(path.Data) is { Count: > 0 } points =>
            new Rect2(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y)),
        _ => new Rect2(-1, -1, 1, 1),
    };

    private static Rect2 Rect(Point2 a, Point2 b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
}
