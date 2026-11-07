// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core;

/// <summary>A point i
/// n millimetres (world coordinates are Y-up).</summary>
public readonly record struct Point2(double X, double Y)
{
    public static Point2 Origin { get; } = new(0, 0);

    public static Point2 operator +(Point2 left, Point2 right) => new(left.X + right.X, left.Y + right.Y);

    public static Point2 operator -(Point2 left, Point2 right) => new(left.X - right.X, left.Y - right.Y);

    public static Point2 Add(Point2 left, Point2 right) => left + right;

    public static Point2 Subtract(Point2 left, Point2 right) => left - right;

    /// <summary>Rotates the point counter-clockwise around the origin by a multiple of 90 degrees (exact).</summary>
    public Point2 Rotate(Rotation rotation) => rotation switch
    {
        Rotation.R0 => this,
        Rotation.R90 => new(-Y, X),
        Rotation.R180 => new(-X, -Y),
        Rotation.R270 => new(Y, -X),
        _ => throw new ArgumentOutOfRangeException(nameof(rotation), rotation, null),
    };

    public override string ToString() => FormattableString.Invariant($"({X}, {Y})");
}
