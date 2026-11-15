// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>Some items of one symbol's drawing (CE-12): graphics by index, connection points by symbol pin, property
/// texts by anchor name. What the select tool holds and what Move, Rotate, Mirror and Delete act on.</summary>
public sealed record SymbolItems(IReadOnlySet<int> Primitives, IReadOnlySet<string> Pins, IReadOnlySet<string> Anchors)
{
    public static SymbolItems None { get; } = new(new HashSet<int>(), new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));

    public bool IsEmpty => Primitives.Count == 0 && Pins.Count == 0 && Anchors.Count == 0;

    public int Count => Primitives.Count + Pins.Count + Anchors.Count;

    public static SymbolItems Of(IEnumerable<int>? primitives = null, IEnumerable<string>? pins = null, IEnumerable<string>? anchors = null) =>
        new(new HashSet<int>(primitives ?? []), new HashSet<string>(pins ?? [], StringComparer.Ordinal), new HashSet<string>(anchors ?? [], StringComparer.Ordinal));

    /// <summary>Every item of <paramref name="symbol"/> (Ctrl+A).</summary>
    public static SymbolItems All(LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return Of(Enumerable.Range(0, symbol.Graphics.Count), symbol.Pins.Select(p => p.Id), symbol.Anchors.Select(a => a.Name));
    }

    public bool SetEquals(SymbolItems other) =>
        other is not null && Primitives.SetEquals(other.Primitives) && Pins.SetEquals(other.Pins) && Anchors.SetEquals(other.Anchors);
}

/// <summary>How a primitive, a point and a direction move, turn and mirror (plain geometry; Y up, as a page).</summary>
public static class PrimitiveGeometry
{
    public static Point2 Turn(Point2 p, Point2 about) => (p - about).Rotate(Rotation.R90) + about;

    public static Point2 Mirror(Point2 p, double aboutX) => new((2 * aboutX) - p.X, p.Y);

    public static Direction Turn(Direction d) => d switch
    {
        Direction.Right => Direction.Up,
        Direction.Up => Direction.Left,
        Direction.Left => Direction.Down,
        _ => Direction.Right,
    };

    public static Direction Mirror(Direction d) => d switch
    {
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => d,
    };

    /// <summary>The primitive with every point mapped (a path through <see cref="PathGeometry"/>, its arcs as a move
    /// keeps them: use <see cref="Turn(Primitive, Point2)"/> and <see cref="Mirror(Primitive, double)"/> to turn or mirror).</summary>
    public static Primitive Map(Primitive primitive, Func<Point2, Point2> map) => primitive switch
    {
        LinePrimitive l => l with { From = map(l.From), To = map(l.To) },
        RectanglePrimitive r => r with { Corner1 = map(r.Corner1), Corner2 = map(r.Corner2) },
        PolylinePrimitive p => p with { Points = [.. p.Points.Select(map)] },
        CirclePrimitive c => c with { Center = map(c.Center) },
        ArcPrimitive a => a with { Center = map(a.Center) },
        EllipsePrimitive e => e with { Center = map(e.Center) },
        TextPrimitive t => t with { Position = map(t.Position) },
        PathPrimitive path => path with { Data = PathGeometry.Transform(path.Data, map) ?? path.Data },
        _ => primitive,
    };

    public static Primitive Move(Primitive primitive, Point2 by) => Map(primitive, p => p + by);

    /// <summary>A quarter turn counter-clockwise about <paramref name="about"/>.</summary>
    public static Primitive Turn(Primitive primitive, Point2 about)
    {
        if (primitive is PathPrimitive path)
        {
            return path with { Data = PathGeometry.Transform(path.Data, p => Turn(p, about), turnDeg: 90) ?? path.Data };
        }

        var moved = Map(primitive, p => Turn(p, about));
        return moved switch
        {
            ArcPrimitive a => a with { StartAngleDeg = Normal(a.StartAngleDeg + 90) },
            EllipsePrimitive e => e with { RadiusX = e.RadiusY, RadiusY = e.RadiusX },
            _ => moved,
        };
    }

    /// <summary>Mirrored left / right about the vertical line x = <paramref name="aboutX"/>.</summary>
    public static Primitive Mirror(Primitive primitive, double aboutX)
    {
        if (primitive is PathPrimitive path)
        {
            return path with { Data = PathGeometry.Transform(path.Data, p => Mirror(p, aboutX), flips: true) ?? path.Data };
        }

        var moved = Map(primitive, p => Mirror(p, aboutX));
        return moved is ArcPrimitive a ? a with { StartAngleDeg = Normal(180 - a.StartAngleDeg - a.SweepAngleDeg) } : moved;
    }

    /// <summary>The box of the items of a symbol (the centre Rotate and Mirror turn about).</summary>
    public static Rect2? Bounds(LibrarySymbol symbol, SymbolItems items)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        ArgumentNullException.ThrowIfNull(items);
        var points = new List<Point2>();
        for (var i = 0; i < symbol.Graphics.Count; i++)
        {
            if (items.Primitives.Contains(i))
            {
                points.AddRange(PointsOf(symbol.Graphics[i]));
            }
        }

        points.AddRange(symbol.Pins.Where(p => items.Pins.Contains(p.Id)).Select(p => p.Position));
        points.AddRange(symbol.Anchors.Where(a => items.Anchors.Contains(a.Name)).Select(a => a.Point));
        return points.Count == 0 ? null : new Rect2(points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
    }

    /// <summary>The points a primitive spans (a circle's and an ellipse's extreme points, an arc's centre box).</summary>
    public static IEnumerable<Point2> PointsOf(Primitive primitive) => primitive switch
    {
        LinePrimitive l => [l.From, l.To],
        RectanglePrimitive r => [r.Corner1, r.Corner2],
        PolylinePrimitive p => p.Points,
        CirclePrimitive c => [c.Center + new Point2(-c.Radius, -c.Radius), c.Center + new Point2(c.Radius, c.Radius)],
        ArcPrimitive a => [a.Center + new Point2(-a.Radius, -a.Radius), a.Center + new Point2(a.Radius, a.Radius)],
        EllipsePrimitive e => [e.Center + new Point2(-e.RadiusX, -e.RadiusY), e.Center + new Point2(e.RadiusX, e.RadiusY)],
        TextPrimitive t => [t.Position],
        PathPrimitive path => PathGeometry.Sample(path.Data),
        _ => [],
    };

    private static double Normal(double degrees) => ((degrees % 360) + 360) % 360;
}

/// <summary>
/// The named edits of a drawing (CE-10…CE-12): each is one undo step through <see cref="FunctionEdits.ChangeSymbol"/>,
/// so the first edit of a writable symbol only this part uses takes it into the draft. A symbol pin removed here leaves
/// the part pin, and its map entry goes with it.
/// </summary>
public static class SymbolEdits
{
    /// <summary>Several shapes in one step (SVG import, graphics from a symbol).</summary>
    public static IPartEdit AddMany(LibrarySymbol basis, IReadOnlyList<Primitive> primitives, string description)
    {
        ArgumentNullException.ThrowIfNull(primitives);
        return FunctionEdits.ChangeSymbol(description, basis, s => s with { Graphics = [.. s.Graphics, .. primitives] });
    }

    public static IPartEdit Add(LibrarySymbol basis, Primitive primitive, string shapeName) =>
        FunctionEdits.ChangeSymbol(LibraryStrings.Format(LibraryStrings.StepAddShape, shapeName), basis, s => s with { Graphics = [.. s.Graphics, primitive] });

    public static IPartEdit Move(LibrarySymbol basis, SymbolItems items, Point2 by)
    {
        ArgumentNullException.ThrowIfNull(items);
        return FunctionEdits.ChangeSymbol(LibraryStrings.Format(LibraryStrings.StepMoveItems, items.Count.ToString(CultureInfo.InvariantCulture)), basis, s => s with
        {
            Graphics = [.. s.Graphics.Select((g, i) => Carries(items, g, i) ? PrimitiveGeometry.Move(g, by) : g)],
            Pins = [.. s.Pins.Select(p => items.Pins.Contains(p.Id) ? p with { Position = p.Position + by } : p)],
            Anchors = [.. s.Anchors.Select(a => items.Anchors.Contains(a.Name) ? a with { Point = a.Point + by } : a)],
        });
    }

    /// <summary>R (CE-12): a quarter turn counter-clockwise about the items' centre, snapped to the pin grid; pins turn
    /// their outward direction too.</summary>
    public static IPartEdit Turn(LibrarySymbol basis, SymbolItems items)
    {
        ArgumentNullException.ThrowIfNull(basis);
        ArgumentNullException.ThrowIfNull(items);
        return FunctionEdits.ChangeSymbol(LibraryStrings.Format(LibraryStrings.StepTurnItems, items.Count.ToString(CultureInfo.InvariantCulture)), basis, s =>
        {
            if (PrimitiveGeometry.Bounds(s, items) is not { } box)
            {
                return s;
            }

            var about = DrawSnap.Snap(new Point2((box.MinX + box.MaxX) / 2, (box.MinY + box.MaxY) / 2), DrawSnap.PinStep);
            return s with
            {
                Graphics = [.. s.Graphics.Select((g, i) => Carries(items, g, i) ? PrimitiveGeometry.Turn(g, about) : g)],
                Pins = [.. s.Pins.Select(p => items.Pins.Contains(p.Id) ? p with { Position = PrimitiveGeometry.Turn(p.Position, about), Outward = PrimitiveGeometry.Turn(p.Outward) } : p)],
                Anchors = [.. s.Anchors.Select(a => items.Anchors.Contains(a.Name) ? a with { Point = PrimitiveGeometry.Turn(a.Point, about) } : a)],
            };
        });
    }

    /// <summary>M (CE-12): mirrored left / right about the items' centre.</summary>
    public static IPartEdit Mirror(LibrarySymbol basis, SymbolItems items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return FunctionEdits.ChangeSymbol(LibraryStrings.Format(LibraryStrings.StepMirrorItems, items.Count.ToString(CultureInfo.InvariantCulture)), basis, s =>
        {
            if (PrimitiveGeometry.Bounds(s, items) is not { } box)
            {
                return s;
            }

            var about = DrawSnap.Snap(new Point2((box.MinX + box.MaxX) / 2, 0), DrawSnap.PinStep).X;
            return s with
            {
                Graphics = [.. s.Graphics.Select((g, i) => Carries(items, g, i) ? PrimitiveGeometry.Mirror(g, about) : g)],
                Pins = [.. s.Pins.Select(p => items.Pins.Contains(p.Id) ? p with { Position = PrimitiveGeometry.Mirror(p.Position, about), Outward = PrimitiveGeometry.Mirror(p.Outward) } : p)],
                Anchors = [.. s.Anchors.Select(a => items.Anchors.Contains(a.Name) ? a with { Point = PrimitiveGeometry.Mirror(a.Point, about), HAlign = Flip(a.HAlign) } : a)],
            };
        });
    }

    /// <summary>Del: the items go. A removed symbol pin takes its bound graphics and its map entry (the part pin stays).</summary>
    public static IPartEdit Delete(LibrarySymbol basis, SymbolItems items, string role)
    {
        ArgumentNullException.ThrowIfNull(basis);
        ArgumentNullException.ThrowIfNull(items);
        return new ComponentEdit(LibraryStrings.Format(LibraryStrings.StepDeleteItems, items.Count.ToString(CultureInfo.InvariantCulture)), d =>
        {
            var s = d.Symbols.TryGetValue(basis.Id, out var own) ? own : basis;
            var symbol = s with
            {
                Graphics = [.. s.Graphics.Where((g, i) => !items.Primitives.Contains(i) && (g.Pin is null || !items.Pins.Contains(g.Pin)))],
                Pins = [.. s.Pins.Where(p => !items.Pins.Contains(p.Id))],
                Anchors = [.. s.Anchors.Where(a => !items.Anchors.Contains(a.Name))],
            };
            var next = d.WithSymbol(symbol);
            if (items.Pins.Count == 0 || next.Part.SymbolMaps.FirstOrDefault(m => m.Role == role) is not { } map)
            {
                return next;
            }

            var pinMap = map.PinMap.RemoveRange(items.Pins);
            return FunctionEdits.WithMap(next, map with { PinMap = pinMap });
        });
    }

    /// <summary>K-07: a name of the symbol in one language (empty removes it); the English one is the tab's title.</summary>
    public static IPartEdit Name(string language, string value) =>
        SymbolChange(LibraryStrings.Format(LibraryStrings.StepSymbolField, LibraryStrings.FieldNameEn), s => s with
        {
            Names = string.IsNullOrWhiteSpace(value) ? s.Names.Remove(language) : s.Names.SetItem(language, value.Trim()),
        });

    public static IPartEdit Description(string value) =>
        SymbolChange(LibraryStrings.Format(LibraryStrings.StepSymbolField, LibraryStrings.FieldDescription), s => s with { Description = value.Trim() });

    /// <summary>Keywords separated by commas.</summary>
    public static IPartEdit Keywords(string value) =>
        SymbolChange(LibraryStrings.Format(LibraryStrings.StepSymbolField, LibraryStrings.FieldKeywords), s => s with
        {
            Keywords = [.. (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.Ordinal)],
        });

    private static ComponentEdit SymbolChange(string description, Func<LibrarySymbol, LibrarySymbol> change) =>
        new(description, d =>
        {
            if (SymbolMode.SymbolOf(d) is not { } symbol)
            {
                return d;
            }

            var next = change(symbol);
            return d.WithSymbol(next).WithPart(d.Part with { Mpn = SymbolMode.Name(next), Description = next.Description });
        });

    /// <summary>The style of the selected graphics (CE-10 Style group): width, dash, fill; null leaves that part.</summary>
    public static IPartEdit Style(LibrarySymbol basis, IReadOnlySet<int> primitives, double? widthMm, DashStyle? dash, bool? filled)
    {
        ArgumentNullException.ThrowIfNull(primitives);
        return FunctionEdits.ChangeSymbol(LibraryStrings.StepStyle, basis, s => s with
        {
            Graphics = [.. s.Graphics.Select((g, i) => primitives.Contains(i) ? Styled(g, widthMm, dash, filled) : g)],
        });
    }

    /// <summary>One graphic replaced (a geometry field of Properties, a grip drag).</summary>
    public static IPartEdit Replace(LibrarySymbol basis, int index, Primitive primitive, string field) =>
        FunctionEdits.ChangeSymbol(LibraryStrings.Format(LibraryStrings.StepChange, field), basis, s =>
            index < 0 || index >= s.Graphics.Count ? s : s with { Graphics = [.. s.Graphics.Select((g, i) => i == index ? primitive with { Style = g.Style, Pin = g.Pin } : g)] });

    /// <summary>The style for new shapes: null fields = the drawing style's defaults (0.35 mm, solid, no fill).</summary>
    public static PrimitiveStyle? StyleOf(double? widthMm, DashStyle? dash, bool filled) =>
        widthMm is null && dash is null && !filled ? null : new PrimitiveStyle { StrokeWidthMm = widthMm, Dash = dash, Fill = filled ? 0x000000u : null };

    private static Primitive Styled(Primitive primitive, double? widthMm, DashStyle? dash, bool? filled)
    {
        var style = primitive.Style ?? new PrimitiveStyle();
        style = style with
        {
            StrokeWidthMm = widthMm ?? style.StrokeWidthMm,
            Dash = dash ?? style.Dash,
            Fill = filled is null ? style.Fill : filled.Value ? 0x000000u : null,
        };
        return primitive with { Style = style == new PrimitiveStyle() ? null : style };
    }

    /// <summary>A graphic the items move: one of them, or one bound to a pin of them (a pin's stub goes with it).</summary>
    private static bool Carries(SymbolItems items, Primitive graphic, int index) =>
        items.Primitives.Contains(index) || (graphic.Pin is { } pin && items.Pins.Contains(pin));

    private static HorizontalAlign Flip(HorizontalAlign align) => align switch
    {
        HorizontalAlign.Left => HorizontalAlign.Right,
        HorizontalAlign.Right => HorizontalAlign.Left,
        _ => align,
    };
}

/// <summary>The snaps of the editor (CE-03): pins and property texts 2.5 mm, graphics 1.25 mm, Alt 0.25 mm.</summary>
public static class DrawSnap
{
    public const double PinStep = 2.5;

    public const double GraphicStep = 1.25;

    public const double FineStep = 0.25;

    public static double Step(bool fine) => fine ? FineStep : GraphicStep;

    public static Point2 Snap(Point2 p, double step) =>
        step <= 0 ? p : new Point2(Math.Round(p.X / step) * step, Math.Round(p.Y / step) * step);

    /// <summary>Shift while drawing a line: the end on the nearest 45° ray from the start.</summary>
    public static Point2 Angle45(Point2 from, Point2 to)
    {
        var d = to - from;
        var length = Math.Sqrt((d.X * d.X) + (d.Y * d.Y));
        if (length == 0)
        {
            return to;
        }

        var angle = Math.Round(Math.Atan2(d.Y, d.X) / (Math.PI / 4)) * (Math.PI / 4);
        var x = Math.Round(Math.Cos(angle), 12);
        var y = Math.Round(Math.Sin(angle), 12);
        var along = Math.Abs(x) > 0 && Math.Abs(y) > 0 ? Math.Max(Math.Abs(d.X), Math.Abs(d.Y)) * Math.Sqrt(2) : length;
        return from + new Point2(x * along, y * along);
    }
}
