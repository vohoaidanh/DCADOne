// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

public sealed class PrimitivesTests
{
    [Fact]
    public void DrawingPrimitives_AndStyles()
    {
        var style = new PrimitiveStyle
        {
            Stroke = 0xFF0000,
            StrokeWidthMm = 0.5,
            Fill = 0x00FF00,
            Dash = DashStyle.DashDot,
        };

        var path = new PathPrimitive("M 0 0 L 10 10 Z") { Style = style };
        Assert.Equal("M 0 0 L 10 10 Z", path.Data);
        Assert.Equal(style, path.Style);

        var ellipse = new EllipsePrimitive(new Point2(5, 5), 10, 5) { Style = style };
        Assert.Equal(new Point2(5, 5), ellipse.Center);
        Assert.Equal(10, ellipse.RadiusX);
        Assert.Equal(5, ellipse.RadiusY);
        Assert.Equal(style, ellipse.Style);

        var text = new TextPrimitive(new Point2(1, 2), "Test", 3.5, HorizontalAlign.Center, VerticalAlign.Middle, Rotation.R90);
        Assert.Equal(new Point2(1, 2), text.Position);
        Assert.Equal("Test", text.Text);
        Assert.Equal(3.5, text.HeightMm);
        Assert.Equal(HorizontalAlign.Center, text.HAlign);
        Assert.Equal(VerticalAlign.Middle, text.VAlign);
        Assert.Equal(Rotation.R90, text.Rotation);
    }
    [Fact]
    public void TypedIds_RoundTripThroughTextAndCompareByValue()
    {
        var id = DeviceId.New();
        var other = DeviceId.New();

        Assert.Equal(id, DeviceId.Parse(id.ToString()));
        Assert.NotEqual(id, other);
        Assert.True(id < other || id > other);
        var same = DeviceId.Parse(id.ToString());
        Assert.True(id <= same && id >= same);
        Assert.Equal(0, id.CompareTo(DeviceId.Parse(id.ToString())));
    }

    [Fact]
    public void IdOrdering_MatchesTextOrdering()
    {
        // Saved files sort by id; the comparison must agree with the textual form.
        var ids = Enumerable.Range(0, 200).Select(_ => WireId.New()).ToList();

        Assert.Equal(ids.Order().Select(i => i.ToString()), ids.Select(i => i.ToString()).Order(StringComparer.Ordinal));
        Assert.Equal(7, ids[0].Value.Version);
    }

    [Theory]
    [InlineData("Bosch/0332019150", "bosch/0332019150", "bosch", "0332019150")]
    [InlineData("  te/1-967616-1 ", "te/1-967616-1", "te", "1-967616-1")]
    [InlineData("dcad/inline-connector", "dcad/inline-connector", "dcad", "inline-connector")]
    public void PartId_Parse_NormalizesToLowerCase(string text, string expected, string manufacturer, string mpn)
    {
        var id = PartId.Parse(text);

        Assert.Equal(expected, id.Value);
        Assert.Equal(manufacturer, id.Manufacturer);
        Assert.Equal(mpn, id.Mpn);
        Assert.Equal(expected, id.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nopart")]
    [InlineData("/mpn")]
    [InlineData("mfr/")]
    [InlineData("a/b/c")]
    [InlineData("bosch/0 332 019 150")]
    [InlineData("bosch/abc#1")]
    public void PartId_TryParse_RejectsInvalidText(string? text)
    {
        Assert.False(PartId.TryParse(text, out _));
    }

    [Fact]
    public void PartId_Parse_ThrowsOnInvalidText()
    {
        Assert.Throws<FormatException>(() => PartId.Parse("invalid"));
    }

    [Fact]
    public void PartId_DefaultAndOrdering()
    {
        Assert.Equal(string.Empty, default(PartId).Value);
        Assert.Equal(string.Empty, default(PartId).Manufacturer);
        Assert.Equal(string.Empty, default(PartId).Mpn);
        var a = PartId.Parse("a/1");
        var b = PartId.Parse("b/1");
        Assert.True(a < b && a <= b && b > a && b >= a);
    }

    [Fact]
    public void PinRefs_CompareByDeviceThenPortThenPin()
    {
        var device = DeviceId.Parse("00000000-0000-7000-8000-000000000001");
        var later = DeviceId.Parse("00000000-0000-7000-8000-000000000002");
        var p1 = new PinRef(device, "X1", "1");
        var p2 = new PinRef(device, new LocalPinRef("X1", "2"));
        var p3 = new PinRef(later, "A", "1");

        Assert.True(p1 < p2 && p2 < p3 && p3 > p1 && p1 <= new PinRef(device, "X1", "1") && p3 >= p2);
        Assert.Equal(new LocalPinRef("X1", "2"), p2.Local);
        Assert.Equal("X1.2", p2.Local.ToString());
        Assert.EndsWith(":X1.1", p1.ToString(), StringComparison.Ordinal);
        Assert.True(new LocalPinRef("A", "1") < new LocalPinRef("B", "0"));
        Assert.True(new LocalPinRef("A", "2") >= new LocalPinRef("A", "1"));
        Assert.True(new LocalPinRef("A", "1") <= new LocalPinRef("A", "1"));
        Assert.True(new LocalPinRef("B", "1") > new LocalPinRef("A", "9"));
    }

    [Fact]
    public void DevicePortRefs_Compare()
    {
        var device = DeviceId.Parse("00000000-0000-7000-8000-000000000001");
        var a = new DevicePortRef(device, "X1");
        var b = new DevicePortRef(device, "X2");

        Assert.True(a < b && a <= b && b > a && b >= a);
        Assert.EndsWith(":X1", a.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Point2_ArithmeticAndExactRotation()
    {
        var p = new Point2(3, 4);

        Assert.Equal(new Point2(4, 6), p + new Point2(1, 2));
        Assert.Equal(new Point2(2, 2), Point2.Subtract(p, new Point2(1, 2)));
        Assert.Equal(new Point2(4, 6), Point2.Add(p, new Point2(1, 2)));
        Assert.Equal(new Point2(-4, 3), p.Rotate(Rotation.R90));
        Assert.Equal(new Point2(-3, -4), p.Rotate(Rotation.R180));
        Assert.Equal(new Point2(4, -3), p.Rotate(Rotation.R270));
        Assert.Equal(p, p.Rotate(Rotation.R0));
        Assert.Equal("(3, 4)", p.ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => p.Rotate((Rotation)7));
    }

    [Fact]
    public void Rect2_NormalizesCornersAndIntersects()
    {
        var r = Rect2.FromCorners(new Point2(10, 10), new Point2(0, 0));

        Assert.Equal(0, r.MinX);
        Assert.Equal(10, r.Width);
        Assert.Equal(10, r.Height);
        Assert.True(r.Contains(new Point2(5, 5)));
        Assert.False(r.Contains(new Point2(11, 5)));
        Assert.True(r.Intersects(new Rect2(9, 9, 20, 20)));
        Assert.False(r.Intersects(new Rect2(11, 11, 20, 20)));
        Assert.Equal(new Rect2(0, 0, 20, 20), r.Union(new Rect2(15, 15, 20, 20)));
    }

    [Fact]
    public void Rotation_AddsModulo360()
    {
        Assert.Equal(Rotation.R0, Rotation.R270.Add(Rotation.R90));
        Assert.Equal(270, Rotation.R270.ToDegrees());
    }
}
