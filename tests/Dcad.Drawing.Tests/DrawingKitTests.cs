// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.Drawing.Tests;

/// <summary>ADR 0022 D1: the drawing kit on its own - the tools, the snaps, the geometry of primitives, SVG paths and import, its texts.
/// The component editor's tests cover the same code through the editor.</summary>
public sealed class DrawingKitTests
{
    private static IDrawTool Tool(string id) => DrawTools.Create(id) ?? throw new InvalidOperationException(id);

    [Fact]
    public void EveryToolHasAKey_AndAnUnknownIdIsNoTool()
    {
        Assert.All(DrawTools.Ids, id => Assert.NotNull(DrawTools.Create(id)));
        Assert.Equal(DrawTools.Line, DrawTools.FromKey('l'));
        Assert.Equal(DrawTools.Text, DrawTools.FromKey('T'));
        Assert.Null(DrawTools.FromKey('Z'));
        Assert.Null(DrawTools.Create("dimension"));
    }

    [Fact]
    public void ALine_IsTwoPresses_OnTheGrid_AndTheToolStaysArmed()
    {
        var line = Tool(DrawTools.Line);

        Assert.Null(line.Press(new Point2(0.1, 0.2), ToolModifiers.None));
        Assert.True(line.IsBusy);
        var result = line.Press(new Point2(10.1, 4.9), ToolModifiers.None);

        var made = Assert.IsType<LinePrimitive>(result?.Shape);
        Assert.Equal((new Point2(0, 0), new Point2(10, 5)), (made.From, made.To));
        Assert.False(line.IsBusy);
        Assert.Null(line.Press(new Point2(20, 20), ToolModifiers.None)); // armed again
    }

    [Fact]
    public void ShiftKeepsALineOnA45DegreeRay_AndEscDropsWhatIsDrawn()
    {
        var line = Tool(DrawTools.Line);
        line.Press(Point2.Origin, ToolModifiers.None);

        var made = Assert.IsType<LinePrimitive>(line.Press(new Point2(10, 1.25), ToolModifiers.Shift)?.Shape);
        Assert.Equal(0, made.To.Y, 6);

        line.Press(Point2.Origin, ToolModifiers.None);
        line.Cancel();
        Assert.False(line.IsBusy);
    }

    [Fact]
    public void ARectangle_ACircle_APolyline_AndAText_AreMadeByTheirGestures()
    {
        var rectangle = Tool(DrawTools.Rectangle);
        rectangle.Press(Point2.Origin, ToolModifiers.None);
        Assert.IsType<RectanglePrimitive>(rectangle.Press(new Point2(20, 10), ToolModifiers.None)?.Shape);

        var circle = Tool(DrawTools.Circle);
        circle.Press(Point2.Origin, ToolModifiers.None);
        Assert.Equal(5, Assert.IsType<CirclePrimitive>(circle.Press(new Point2(5, 0), ToolModifiers.None)?.Shape).Radius, 6);

        var polyline = Tool(DrawTools.Polyline);
        polyline.Press(Point2.Origin, ToolModifiers.None);
        polyline.Press(new Point2(10, 0), ToolModifiers.None);
        polyline.Press(new Point2(10, 10), ToolModifiers.None);
        Assert.True(Assert.IsType<PolylinePrimitive>(polyline.Key(ToolKey.Close)?.Shape).Closed);

        var text = Tool(DrawTools.Text).Press(new Point2(3.1, 3.1), ToolModifiers.None);
        Assert.Null(text?.Shape);
        Assert.Equal(new Point2(2.5, 2.5), text?.TextAt); // the host places the text box there
    }

    [Fact]
    public void TheSnap_TakesTheStepItIsGiven_AndAltIsFine()
    {
        Assert.Equal(new Point2(5, 10), DrawSnap.Snap(new Point2(4.9, 11.2), 5)); // a formboard's step
        Assert.Equal(new Point2(4.9, 11.2), DrawSnap.Snap(new Point2(4.9, 11.2), 0));
        Assert.Equal(DrawSnap.FineStep, DrawSnap.Step(fine: true));
        Assert.Equal(DrawSnap.GraphicStep, DrawSnap.Step(fine: false));
    }

    [Fact]
    public void APrimitive_Moves_Turns_AndMirrors()
    {
        var line = new LinePrimitive(new Point2(0, 0), new Point2(10, 0));

        Assert.Equal(new LinePrimitive(new Point2(1, 2), new Point2(11, 2)), PrimitiveGeometry.Move(line, new Point2(1, 2)));
        var turned = Assert.IsType<LinePrimitive>(PrimitiveGeometry.Turn(line, Point2.Origin));
        Assert.Equal(10, turned.To.Y, 6);
        Assert.Equal(-10, Assert.IsType<LinePrimitive>(PrimitiveGeometry.Mirror(line, 0)).To.X, 6);
        Assert.Equal([new Point2(-2, -2), new Point2(2, 2)], PrimitiveGeometry.PointsOf(new CirclePrimitive(Point2.Origin, 2)));
    }

    [Fact]
    public void APath_IsReadAndWrittenBack_AndMovedPointByPoint()
    {
        var segments = PathGeometry.Parse("M 0 0 L 10 0 L 10 10 Z");

        Assert.NotNull(segments);
        Assert.Equal(segments!.Count, PathGeometry.Parse(PathGeometry.Write(segments))!.Count);
        var moved = PathGeometry.Transform("M 0 0 L 10 0", p => p + new Point2(5, 0));
        Assert.StartsWith("M 5", moved, StringComparison.Ordinal);
        Assert.Null(PathGeometry.Parse("M 0 0 Q bad"));
    }

    [Fact]
    public void AnSvg_IsImportedAsPrimitives_AndABrokenOneSaysWhy()
    {
        var svg = Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 20 10'><rect x='0' y='0' width='20' height='10'/><line x1='0' y1='0' x2='20' y2='10'/></svg>");

        var read = SvgImport.Read(svg, heightMm: 10);

        Assert.Null(read.Error);
        Assert.Equal(2, read.Shapes.Count);
        Assert.Equal(DrawingStrings.SvgInvalid, SvgImport.Read(Encoding.UTF8.GetBytes("<html/>"), 10).Error);
        Assert.Equal(DrawingStrings.SvgInvalid, SvgImport.Read(Encoding.UTF8.GetBytes("not xml"), 10).Error);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryTextOfTheKit_IsWrittenInEveryLanguage(string language)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            foreach (var property in typeof(DrawingStrings).GetProperties().Where(p => p.PropertyType == typeof(string)))
            {
                var text = (string)property.GetValue(null)!;
                Assert.False(string.IsNullOrWhiteSpace(text), property.Name);
                Assert.NotEqual(property.Name, text); // a missing key reads as its own name
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}
