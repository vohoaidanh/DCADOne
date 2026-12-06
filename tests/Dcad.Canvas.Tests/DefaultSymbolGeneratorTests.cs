// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Canvas.Tests;

/// <summary>SY-07, SY-01, SY-02: the symbol of a part nothing else draws.</summary>
public sealed class DefaultSymbolGeneratorTests
{
    private readonly DefaultSymbolGenerator _generator = new();

    private static Part PartWith(params PinDef[] pins) => new()
    {
        Id = PartId.Parse("x/ecu-48"),
        Manufacturer = "X",
        Mpn = "ecu-48",
        Group = ProductGroupId.Ecu,
        ConnectionPoints = [new PortDef { Id = "P", Kind = PortKind.Blade, Pins = ValueList.From(pins) }],
    };

    private static PinDef Pin(string id, PinFunction function = PinFunction.Signal, PinDirection direction = PinDirection.Passive, string name = "") =>
        new() { Id = id, Function = function, Direction = direction, Name = name };

    private static LocalPinRef[] Refs(Part part) => part.ConnectionPoints[0].Pins.Select(p => new LocalPinRef("P", p.Id)).ToArray();

    private static SymbolPinAnchor Anchor(SymbolDef symbol, string pin) => symbol.PinAnchors.Single(a => a.Pin.Pin == pin);

    [Fact]
    public void PassivePins_AreBalancedLeftAndRight()
    {
        var part = PartWith(Pin("1"), Pin("2"));

        var symbol = _generator.Generate(part, Refs(part));

        Assert.Equal(Direction.Left, Anchor(symbol, "1").Outward);
        Assert.Equal(Direction.Right, Anchor(symbol, "2").Outward);
    }

    [Fact]
    public void Sides_FollowTheFunctionAndDirection()
    {
        var part = PartWith(
            Pin("out", direction: PinDirection.Out),
            Pin("in", direction: PinDirection.In),
            Pin("bat", PinFunction.Power),
            Pin("gnd", PinFunction.Ground));

        var symbol = _generator.Generate(part, Refs(part));

        Assert.Equal(Direction.Right, Anchor(symbol, "out").Outward);
        Assert.Equal(Direction.Left, Anchor(symbol, "in").Outward);
        Assert.Equal(Direction.Up, Anchor(symbol, "bat").Outward);
        Assert.Equal(Direction.Down, Anchor(symbol, "gnd").Outward);
    }

    [Fact]
    public void TheFirstPin_IsTheInsertionPoint()
    {
        var part = PartWith(Pin("1"), Pin("2"), Pin("3"));

        Assert.Equal(new Point2(0, 0), _generator.Generate(part, Refs(part)).PinAnchors[0].Position);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(48)]
    public void EveryConnectionPoint_LiesOnTheGrid_AndIsDistinct(int count)
    {
        var part = PartWith(Enumerable.Range(1, count).Select(i => Pin($"{i}", i % 9 == 0 ? PinFunction.Power : PinFunction.Signal)).ToArray());

        var symbol = _generator.Generate(part, Refs(part));

        Assert.Equal(count, symbol.PinAnchors.Count);
        Assert.Equal(count, symbol.PinAnchors.Select(a => a.Position).Distinct().Count());
        Assert.All(symbol.PinAnchors, a =>
        {
            Assert.Equal(0, a.Position.X % 2.5, 6);
            Assert.Equal(0, a.Position.Y % 2.5, 6);
        });
    }

    [Fact]
    public void EveryPin_HasAStubEndingOnItsConnectionPoint()
    {
        var part = PartWith(Pin("1"), Pin("2"), Pin("3", PinFunction.Power), Pin("4", PinFunction.Ground));

        var symbol = _generator.Generate(part, Refs(part));

        var stubs = symbol.Graphics.OfType<LinePrimitive>().ToList();
        Assert.All(symbol.PinAnchors, a =>
        {
            var stub = Assert.Single(stubs, s => s.To == a.Position);
            var length = Math.Abs(stub.To.X - stub.From.X) + Math.Abs(stub.To.Y - stub.From.Y);
            Assert.Equal(2.5, length, 6);
        });
    }

    [Fact]
    public void Names_StayInsideTheBodyAndDoNotOverlap()
    {
        var part = PartWith(
            Pin("1", direction: PinDirection.In, name: new string('L', 40)),
            Pin("2", direction: PinDirection.Out, name: new string('R', 40)));

        var symbol = _generator.Generate(part, Refs(part));

        var box = symbol.Graphics.OfType<RectanglePrimitive>().Single();
        var minX = Math.Min(box.Corner1.X, box.Corner2.X);
        var maxX = Math.Max(box.Corner1.X, box.Corner2.X);
        // CR-19: the names are texts of the placed symbol; the box gives where each goes and how wide it may be.
        Assert.DoesNotContain(symbol.Graphics.OfType<TextPrimitive>(), t => t.HeightMm == 2);
        var names = symbol.Anchors.Where(a => a.Name.StartsWith("pin.name:", StringComparison.Ordinal)).OrderBy(a => a.Point.X).ToList();
        Assert.Equal(["pin.name:P.1", "pin.name:P.2"], names.Select(a => a.Name));
        Assert.Equal(HorizontalAlign.Right, names[1].HAlign);
        Assert.True(names[0].Point.X >= minX);
        Assert.True(names[0].Point.X + names[0].MaxWidthMm!.Value <= names[1].Point.X - names[1].MaxWidthMm!.Value + 1e-6);
        Assert.True(names[1].Point.X <= maxX + 1e-6);
    }

    [Fact]
    public void TheTitle_IsThePartNumber()
    {
        var part = PartWith(Pin("1"));

        Assert.Contains(_generator.Generate(part, Refs(part)).Graphics.OfType<TextPrimitive>(), t => t.Text == "ecu-48");
    }

    [Fact]
    public void Generate_IsDeterministic()
    {
        var part = PartWith(Pin("85"), Pin("86"), Pin("30"), Pin("87"));

        Assert.Equal(_generator.Generate(part, Refs(part)), _generator.Generate(part, Refs(part)));
    }

    [Fact]
    public void NoPins_ProducesABox()
    {
        var symbol = _generator.Generate(PartWith(), []);

        Assert.Empty(symbol.PinAnchors);
        Assert.Single(symbol.Graphics.OfType<RectanglePrimitive>());
    }

    [Fact]
    public void APinNamedTwice_IsDrawnOnce()
    {
        var part = PartWith(Pin("1"), Pin("2"));

        var symbol = _generator.Generate(part, [new LocalPinRef("P", "1"), new LocalPinRef("P", "2"), new LocalPinRef("P", "1")]);

        Assert.Equal(2, symbol.PinAnchors.Count);
        Assert.Equal(new Point2(0, 0), symbol.PinAnchors[0].Position);
    }

    [Fact]
    public void AGroundPoint_DrawsTheGroundSymbolWithItsPinOnTop()
    {
        var part = PartWith() with { Group = ProductGroupId.GroundPoint };

        var symbol = _generator.Generate(part, [new LocalPinRef("D", "1")]);

        Assert.Empty(symbol.Graphics.OfType<RectanglePrimitive>());
        var pin = Assert.Single(symbol.PinAnchors);
        Assert.Equal(new Point2(0, 0), pin.Position);
        Assert.Equal(Direction.Up, pin.Outward);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ASplice_IsADotWithAPinPerSide(int count)
    {
        var part = PartWith() with { Group = ProductGroupId.Splice };

        var symbol = _generator.Generate(part, Enumerable.Range(1, count).Select(i => new LocalPinRef("D", $"{i}")).ToArray());

        Assert.Empty(symbol.Graphics.OfType<RectanglePrimitive>());
        Assert.Equal(new Point2(0, 0), symbol.PinAnchors[0].Position);
        Assert.Equal(count, symbol.PinAnchors.Select(a => a.Position).Distinct().Count());
    }

    [Fact]
    public void AGroundPointShowingSeveralPins_IsStillAGround_WithAPinPerPitchOnTop()
    {
        var part = PartWith() with { Group = ProductGroupId.GroundPoint };

        var symbol = _generator.Generate(part, Enumerable.Range(1, 4).Select(i => new LocalPinRef("P", $"{i}")).ToArray());

        Assert.Empty(symbol.Graphics.OfType<RectanglePrimitive>());
        Assert.Equal([0d, 5, 10, 15], symbol.PinAnchors.Select(a => a.Position.X));
        Assert.All(symbol.PinAnchors, a =>
        {
            Assert.Equal(0, a.Position.Y);
            Assert.Equal(Direction.Up, a.Outward);
        });
    }

    [Fact]
    public void ASplice_IsASolidDotOfOnePointFiveMillimetres()
    {
        var part = PartWith() with { Group = ProductGroupId.Splice };
        var half = DrawingStyle.Light.SymbolWidthMm / 2;

        var symbol = _generator.Generate(part, [new LocalPinRef("D", "1"), new LocalPinRef("D", "2")]);

        var radii = symbol.Graphics.OfType<CirclePrimitive>().Select(c => c.Radius).Order().ToList();
        Assert.True(radii[0] <= half, "the innermost ring leaves a hole in the middle");
        Assert.All(radii.Zip(radii.Skip(1)), r => Assert.True(r.Second - r.First <= 2 * half, "two rings leave a gap"));
        Assert.Equal(0.75, radii[^1] + half, 6);
    }

    [Fact]
    public void ASpliceWithManyPins_IsABox()
    {
        var part = PartWith() with { Group = ProductGroupId.Splice };

        var symbol = _generator.Generate(part, Enumerable.Range(1, 5).Select(i => new LocalPinRef("D", $"{i}")).ToArray());

        Assert.Single(symbol.Graphics.OfType<RectanglePrimitive>());
    }

    [Fact]
    public void ADynamicPin_WithNoDefinition_StillGetsASide()
    {
        var symbol = _generator.Generate(PartWith(), [new LocalPinRef("D", "1")]);

        Assert.Equal(Direction.Left, Assert.Single(symbol.PinAnchors).Outward);
    }
}
