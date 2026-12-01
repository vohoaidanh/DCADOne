// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;

namespace Dcad.Drawing;

/// <summary>How a typed point is measured.</summary>
public enum TypedPointKind
{
    /// <summary><c>25</c>: a length from the last point toward the pointer.</summary>
    Along,

    /// <summary><c>25&lt;90</c> or <c>@25&lt;90</c>: a length from the last point at an angle (degrees, counter-clockwise from +X).</summary>
    Polar,

    /// <summary><c>@10,5</c>: a step from the last point.</summary>
    Relative,

    /// <summary><c>120,40</c>: a place on the drawing, in its millimetres.</summary>
    Absolute,
}

/// <summary>
/// CR-35 step 6d / ADR 0022: a point typed while drawing, as CAD takes it - a length along the pointer, a length at an angle, a step from
/// the last point, or a place. Numbers are read with a point for decimals (the invariant culture), whatever the UI language.
/// </summary>
public sealed record TypedPoint(TypedPointKind Kind, double A, double B = 0)
{
    /// <summary>The characters a typed point is made of; a canvas sends only these to <see cref="DrawingController.TypeChar"/>.</summary>
    public static bool IsPart(char c) => char.IsAsciiDigit(c) || c is '.' or ',' or '-' or '@' or '<';

    /// <summary>The point <paramref name="text"/> says, or null when it says none.</summary>
    public static TypedPoint? Parse(string? text)
    {
        var s = text?.Trim() ?? string.Empty;
        var relative = s.StartsWith('@');
        if (relative)
        {
            s = s[1..];
        }

        if (s.Split('<') is { Length: 2 } polar)
        {
            return Number(polar[0]) is { } length && Number(polar[1]) is { } angle ? new TypedPoint(TypedPointKind.Polar, length, angle) : null;
        }

        if (s.Split(',') is { Length: 2 } pair)
        {
            return Number(pair[0]) is { } x && Number(pair[1]) is { } y
                ? new TypedPoint(relative ? TypedPointKind.Relative : TypedPointKind.Absolute, x, y)
                : null;
        }

        return !relative && Number(s) is { } along ? new TypedPoint(TypedPointKind.Along, along) : null;
    }

    /// <summary>
    /// The point measured from <paramref name="from"/> (the tool's last point) toward <paramref name="toward"/> (the pointer); null when it needs a last
    /// point there is not, or a direction the pointer does not give (it is on the last point).
    /// </summary>
    public Point2? Resolve(Point2? from, Point2 toward)
    {
        switch (Kind)
        {
            case TypedPointKind.Absolute:
                return new Point2(A, B);
            case TypedPointKind.Relative when from is { } start:
                return start + new Point2(A, B);
            case TypedPointKind.Polar when from is { } start:
                var radians = B * Math.PI / 180;
                return start + new Point2(Math.Round(A * Math.Cos(radians), 9), Math.Round(A * Math.Sin(radians), 9));
            case TypedPointKind.Along when from is { } start:
                var length = DrawTools.Distance(start, toward);
                if (length < 1e-9)
                {
                    return null;
                }

                var d = toward - start;
                return start + new Point2(d.X / length * A, d.Y / length * A);
            default:
                return null;
        }
    }

    private static double? Number(string text) =>
        double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
        && double.IsFinite(value) ? value : null;
}
