// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>
/// CR-35: the colour a pen draws in. A frame is drawn in the colours of the drawing style (the theme on screen, always light on
/// paper), so a role, not an RGB value, is stored: the frame follows the theme and a print never gets a light-on-light line.
/// </summary>
public enum PenRole
{
    /// <summary>The colour of the frame and of heavy and medium lines.</summary>
    Frame,

    /// <summary>The colour of the zone lines - a thin, light line.</summary>
    Light,

    /// <summary>The colour of text.</summary>
    Text,

    /// <summary>The colour of the small captions of a form.</summary>
    Caption,
}

/// <summary>How a line is drawn: its width in mm and its colour role.</summary>
public sealed record FramePen
{
    public static readonly FramePen Heavy = new() { WidthMm = 0.50 };

    public static readonly FramePen Medium = new() { WidthMm = 0.35 };

    public static readonly FramePen Thin = new() { WidthMm = 0.25, Role = PenRole.Light };

    public double WidthMm { get; init; } = 0.35;

    public PenRole Role { get; init; } = PenRole.Frame;
}

/// <summary>Which point of a text's box sits on the text's position.</summary>
public enum TextAnchor
{
    TopLeft,
    TopCenter,
    TopRight,
    MiddleLeft,
    Center,
    MiddleRight,
    BottomLeft,
    BottomCenter,
    BottomRight,
}

/// <summary>
/// CR-35: one drawn thing of a title block or a plot frame, in millimetres from the origin of what holds it (the paper's lower left
/// corner, or the title block's), y up. A frame is a list of elements and nothing else is drawn by hand; a new kind is a subtype
/// here, a painter in Canvas and a case in the file mapper - no existing kind changes.
/// </summary>
public abstract record FrameElement
{
    /// <summary>Unique within what holds the element.</summary>
    public required string Id { get; init; }

    /// <summary>CR-35 step 6e: locked against change in the editor (picked, never moved, reshaped or deleted) until unlocked.</summary>
    public bool Locked { get; init; }

    /// <summary>The points of the element that must lie inside what holds it (<see cref="FrameValidator"/> checks them).</summary>
    public virtual IEnumerable<(double X, double Y)> Corners => [];

    /// <summary>What is wrong with the element's own settings (a line width, the size of letters), or null. A new kind says its own
    /// rules here, so the validator needs no change for it.</summary>
    public virtual string? StyleProblem => null;

    /// <summary>The problem of a pen, or null.</summary>
    protected static string? PenProblem(FramePen pen) =>
        pen.WidthMm > 0 && pen.WidthMm <= 10 ? null : "needs a line width between 0 and 10 mm";
}

public sealed record LineElement : FrameElement
{
    public required double X1 { get; init; }

    public required double Y1 { get; init; }

    public required double X2 { get; init; }

    public required double Y2 { get; init; }

    public FramePen Pen { get; init; } = FramePen.Medium;

    public override IEnumerable<(double X, double Y)> Corners => [(X1, Y1), (X2, Y2)];

    public override string? StyleProblem => PenProblem(Pen);
}

public sealed record RectangleElement : FrameElement
{
    /// <summary>The lower left corner.</summary>
    public required double X { get; init; }

    public required double Y { get; init; }

    public required double Width { get; init; }

    public required double Height { get; init; }

    public FramePen Pen { get; init; } = FramePen.Medium;

    /// <summary>Filled with the paper colour (so a title block hides what lies under it).</summary>
    public bool Filled { get; init; }

    public override IEnumerable<(double X, double Y)> Corners => [(X, Y), (X + Width, Y + Height)];

    public override string? StyleProblem => PenProblem(Pen);
}

/// <summary>CR-35 step 6: lines through points, closed into a shape when <see cref="Closed"/> (then it may be filled with the paper).</summary>
public sealed record PolylineElement : FrameElement
{
    /// <summary>The most points one polyline holds.</summary>
    public const int MaxPoints = 1000;

    public required ValueList<Point2> Points { get; init; }

    public bool Closed { get; init; }

    /// <summary>A closed polyline is filled with the paper colour (it hides what lies under it).</summary>
    public bool Filled { get; init; }

    public FramePen Pen { get; init; } = FramePen.Medium;

    public override IEnumerable<(double X, double Y)> Corners => Points.Select(p => (p.X, p.Y));

    public override string? StyleProblem =>
        Points.Count is < 2 or > MaxPoints ? $"needs from 2 to {MaxPoints} points" : PenProblem(Pen);
}

/// <summary>CR-35 step 6: a circle around (<see cref="X"/>, <see cref="Y"/>).</summary>
public sealed record CircleElement : FrameElement
{
    public required double X { get; init; }

    public required double Y { get; init; }

    public required double Radius { get; init; }

    /// <summary>Filled with the paper colour.</summary>
    public bool Filled { get; init; }

    public FramePen Pen { get; init; } = FramePen.Medium;

    public override IEnumerable<(double X, double Y)> Corners => [(X - Radius, Y - Radius), (X + Radius, Y + Radius)];

    public override string? StyleProblem => Radius > 0 ? PenProblem(Pen) : "needs a radius above 0";
}

/// <summary>
/// CR-35 step 6: a part of a circle around (<see cref="X"/>, <see cref="Y"/>), from <see cref="StartDeg"/> (0 = to the right) turning
/// <see cref="SweepDeg"/> degrees, counter-clockwise when positive.
/// </summary>
public sealed record ArcElement : FrameElement
{
    public required double X { get; init; }

    public required double Y { get; init; }

    public required double Radius { get; init; }

    public double StartDeg { get; init; }

    public required double SweepDeg { get; init; }

    public FramePen Pen { get; init; } = FramePen.Medium;

    /// <summary>Its two ends and every point of the circle at 0, 90, 180, 270 degrees it passes: its extent, no more.</summary>
    public override IEnumerable<(double X, double Y)> Corners
    {
        get
        {
            var from = Math.Min(StartDeg, StartDeg + SweepDeg);
            var to = Math.Max(StartDeg, StartDeg + SweepDeg);
            yield return At(StartDeg);
            yield return At(StartDeg + SweepDeg);
            for (var quarter = Math.Ceiling(from / 90) * 90; quarter <= to; quarter += 90)
            {
                yield return At(quarter);
            }
        }
    }

    public override string? StyleProblem =>
        !(Radius > 0) ? "needs a radius above 0"
        : SweepDeg == 0 || Math.Abs(SweepDeg) > 360 || double.IsNaN(SweepDeg) || double.IsNaN(StartDeg) ? "needs a sweep from -360 to 360 degrees, not 0"
        : PenProblem(Pen);

    private (double X, double Y) At(double degrees)
    {
        var radians = degrees * Math.PI / 180;
        return (X + (Radius * Math.Cos(radians)), Y + (Radius * Math.Sin(radians)));
    }
}

/// <summary>
/// A text. <see cref="Text"/> may hold <c>{expressions}</c> - <c>{Project.Name}</c>, <c>{Revision[1].Rev}</c>, <c>{page}</c>,
/// <c>{caption.Date}</c>, <c>{a|b|'literal'}</c> for the first that has a value - made into words by the renderer; a text with
/// no braces is just that text.
/// </summary>
public sealed record TextElement : FrameElement
{
    public required double X { get; init; }

    public required double Y { get; init; }

    public string Text { get; init; } = string.Empty;

    public TextAnchor Anchor { get; init; } = TextAnchor.TopLeft;

    /// <summary>Height of the letters in mm.</summary>
    public double HeightMm { get; init; } = 2.6;

    /// <summary>Counter-clockwise, in degrees.</summary>
    public double RotationDeg { get; init; }

    /// <summary>The text is shrunk to this width when it is wider; 0 = never.</summary>
    public double MaxWidthMm { get; init; }

    public PenRole Role { get; init; } = PenRole.Text;

    public override IEnumerable<(double X, double Y)> Corners => [(X, Y)];

    public override string? StyleProblem =>
        HeightMm >= 0.2 && HeightMm <= 200 && MaxWidthMm >= 0 && !double.IsNaN(RotationDeg) ? null : "needs letters from 0.2 to 200 mm high and no negative width";
}
