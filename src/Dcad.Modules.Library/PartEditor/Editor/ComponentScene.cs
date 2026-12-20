// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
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

    /// <summary>ADR 0022: an item's id for the drawing controller - the owner's sub text (<c>prim:0</c>, <c>pin:1</c>, <c>anchor:x</c>).</summary>
    public static string Id(EntityRef owner) => owner.Sub ?? string.Empty;

    /// <summary>The controller's ids of some drawing items.</summary>
    public static IEnumerable<string> IdsOf(SymbolItems items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items.Primitives.Select(Primitive).Concat(items.Pins.Select(Pin)).Concat(items.Anchors.Select(Anchor)).Select(Id);
    }

    /// <summary>The drawing items some of the controller's ids stand for.</summary>
    public static SymbolItems ItemsOf(IEnumerable<string> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return ToItems(ids.Select(id => new EntityRef(Kind, Guid.Empty, id)));
    }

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
/// as a small ring with the part pin past it, on the pin's axis and never over the point (D-94; <c>?</c> when no part
/// pin is mapped), the symbol's own pin name small over the stub only when asked (*Symbol pins*), each property text
/// with a sample value. Built again on every change; no state.
/// </summary>
public static class ComponentScene
{
    private const double PinRing = 0.5;
    private const double LabelHeight = 2.5;
    private const double SmallLabelHeight = 1.8;

    /// <summary>The sample values property texts show (CE-14).</summary>
    public static string SampleOf(string anchor, Part part, IPartCatalog catalog) => anchor switch
    {
        SymbolAnchorNames.Tag => "-" + (SymbolMode.IsCarrier(part) ? TagPrefixes.For(catalog, part.Functions[0].Type) : TagPrefixes.For(catalog, part)) + "1",
        SymbolAnchorNames.Description => part.Description.Length > 0 ? part.Description : "Description",
        SymbolAnchorNames.Part => part.Mpn,
        SymbolAnchorNames.Value => "20 A",
        "label.manufacturer" => part.Manufacturer,
        "label.location" => "+L1",
        _ when anchor.StartsWith("label.attr:", StringComparison.Ordinal) =>
            PartAttributes.ValueOf(part, [], anchor["label.attr:".Length..]) is { Length: > 0 } value ? value : anchor["label.attr:".Length..],
        SymbolAnchorNames.CrossReference => "/3.C4",
        SymbolAnchorNames.Contacts => "13 14",
        _ => anchor,
    };

    public static Scene Build(ComponentFunction? function, Part part, IPartCatalog catalog, bool showSymbolPins = false)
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
            var (labelAt, h, v) = PartPinLabel(at, pin.Outward);
            items.Add(Text(owner, labelAt, label, LabelHeight, h, v));
            if (showSymbolPins && (partPin is not { } named || named.Pin != pin.Id))
            {
                var (nameAt, nh, nv) = SymbolPinLabel(at, pin.Outward);
                items.Add(Text(owner, nameAt, pin.Id, SmallLabelHeight, nh, nv));
            }
        }

        foreach (var anchor in symbol.Anchors)
        {
            items.Add(new TextRenderItem
            {
                Owner = ComponentItems.Anchor(anchor.Name),
                Position = anchor.Point,
                Text = SampleOf(anchor.Name, part, catalog),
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

    /// <summary>The gap between a connection point and its part pin label (D-94).</summary>
    public const double LabelGap = 1.5;

    /// <summary>D-94: the part pin past the connection point, on the pin's axis (world Y is up).</summary>
    public static (Point2 At, HorizontalAlign H, VerticalAlign V) PartPinLabel(Point2 at, Direction outward) => outward switch
    {
        Direction.Left => (at + new Point2(-LabelGap, 0), HorizontalAlign.Right, VerticalAlign.Middle),
        Direction.Right => (at + new Point2(LabelGap, 0), HorizontalAlign.Left, VerticalAlign.Middle),
        Direction.Up => (at + new Point2(0, LabelGap), HorizontalAlign.Center, VerticalAlign.Bottom),
        _ => (at + new Point2(0, -LabelGap), HorizontalAlign.Center, VerticalAlign.Top),
    };

    /// <summary>The symbol's own pin name, small, over the middle of the stub on the body side.</summary>
    private static (Point2 At, HorizontalAlign H, VerticalAlign V) SymbolPinLabel(Point2 at, Direction outward) => outward switch
    {
        Direction.Left => (at + new Point2(1.25, 0.5), HorizontalAlign.Center, VerticalAlign.Bottom),
        Direction.Right => (at + new Point2(-1.25, 0.5), HorizontalAlign.Center, VerticalAlign.Bottom),
        Direction.Up => (at + new Point2(0.6, -1.25), HorizontalAlign.Left, VerticalAlign.Middle),
        _ => (at + new Point2(0.6, 1.25), HorizontalAlign.Left, VerticalAlign.Middle),
    };

    private static TextRenderItem Text(EntityRef owner, Point2 at, string text, double height, HorizontalAlign h, VerticalAlign v)
    {
        var width = text.Length * height * 0.7;
        var minX = h switch { HorizontalAlign.Center => at.X - (width / 2), HorizontalAlign.Right => at.X - width, _ => at.X };
        var minY = v switch { VerticalAlign.Top => at.Y - height, VerticalAlign.Middle => at.Y - (height / 2), _ => at.Y };
        return new()
        {
            Owner = owner,
            Position = at,
            Text = text,
            HeightMm = height,
            HAlign = h,
            VAlign = v,
            Bounds = new Rect2(minX, minY, minX + width, minY + height),
        };
    }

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
