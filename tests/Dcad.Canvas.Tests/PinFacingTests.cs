// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Model;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>S7 DP-05 (facing pins) and DP-04 (two pins on a wire): the geometry on a scene.</summary>
public sealed class PinFacingTests
{
    private static readonly EntityRef Other = EntityRef.Of(Sym(2));
    private static readonly EntityRef Third = EntityRef.Of(Sym(3));
    private static readonly FacingPin Right = new(new LocalPinRef("X1", "2"), new Point2(0, 0), Direction.Right);

    private static PinMarkerRenderItem Pin(EntityRef owner, string pin, Point2 at, Direction leaving, bool connected = false) =>
        new() { Owner = owner, Bounds = new Rect2(at.X, at.Y, at.X, at.Y), Pin = new("X1", pin), Position = at, Direction = leaving, Connected = connected };

    private static SymbolRefRenderItem Body(EntityRef owner, Rect2 box) => new()
    {
        Owner = owner,
        Bounds = box,
        Symbol = new Dcad.Core.Library.SymbolDef { Id = "box" },
        Position = new Point2(box.MinX, box.MinY),
        Rotation = Rotation.R0,
        Mirrored = false,
    };

    [Fact]
    public void AFreePin_Ahead_LeavingTheOtherWay_IsAPartner()
    {
        var scene = new Scene([Pin(Other, "1", new Point2(20, 0), Direction.Left)]);

        var pair = Assert.Single(PinFacing.Partners(scene, [Right]));
        Assert.Equal(new Point2(20, 0), pair.To.Position);
    }

    [Fact]
    public void NotFacing_TooFar_Wired_OrBehindABody_IsNot()
    {
        Assert.Empty(PinFacing.Partners(new Scene([Pin(Other, "1", new Point2(20, 0), Direction.Right)]), [Right])); // same way
        Assert.Empty(PinFacing.Partners(new Scene([Pin(Other, "1", new Point2(60, 0), Direction.Left)]), [Right])); // over 50 mm
        Assert.Empty(PinFacing.Partners(new Scene([Pin(Other, "1", new Point2(20, 0), Direction.Left, connected: true)]), [Right]));
        Assert.Empty(PinFacing.Partners(new Scene([Pin(Other, "1", new Point2(20, 5), Direction.Left)]), [Right])); // another row
        Assert.Empty(PinFacing.Partners(new Scene(
            [Pin(Other, "1", new Point2(30, 0), Direction.Left), Body(Third, new Rect2(10, -5, 15, 5))]), [Right])); // a body between
    }

    [Fact]
    public void TwoPins_TakeTwoPartners()
    {
        var scene = new Scene([Pin(Other, "1", new Point2(20, 0), Direction.Left), Pin(Other, "2", new Point2(-15, 0), Direction.Right)]);
        FacingPin left = new(new LocalPinRef("X1", "1"), new Point2(-5, 0), Direction.Left);

        Assert.Equal(2, PinFacing.Partners(scene, [Right, left]).Count);
    }

    [Fact]
    public void TwoPinsOfASymbol_OnOneSegment_CutTheWire_OnePinDoesNot()
    {
        var self = EntityRef.Of(Sym(1));
        var wire = new WireRenderItem { Owner = EntityRef.Of(W(1)), Bounds = new Rect2(0, 0, 100, 0), Points = ValueList.From([new Point2(0, 0), new Point2(100, 0)]) };
        var scene = new Scene([wire, Pin(self, "2", new Point2(60, 0), Direction.Right), Pin(self, "1", new Point2(40, 0), Direction.Left)]);

        var cut = PinFacing.WireUnder(scene, Sym(1))!.Value;
        Assert.Equal(("1", "2"), (cut.NearStart.Pin, cut.NearEnd.Pin)); // nearer the drawing's start first

        var one = new Scene([wire, Pin(self, "1", new Point2(40, 0), Direction.Left), Pin(self, "2", new Point2(40, 10), Direction.Down)]);
        Assert.Null(PinFacing.WireUnder(one, Sym(1)));
    }
}
