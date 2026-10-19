// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;

namespace Dcad.Canvas.Tests;

/// <summary>M4-T4: default (auto rectangle) symbol generation.</summary>
public sealed class DefaultSymbolGeneratorTests
{
    private readonly DefaultSymbolGenerator _generator = new();

    [Fact]
    public void Generate_TwoPins_OneOnEachSide()
    {
        LocalPinRef[] pins = [new("X1", "1"), new("X1", "2")];

        var symbol = _generator.Generate(pins);

        Assert.Equal(2, symbol.PinAnchors.Count);
        var left = Assert.Single(symbol.PinAnchors, a => a.Outward == Direction.Left);
        var right = Assert.Single(symbol.PinAnchors, a => a.Outward == Direction.Right);
        Assert.Equal(new("X1", "1"), left.Pin);
        Assert.Equal(new("X1", "2"), right.Pin);
        Assert.Equal(0, left.Position.X);
        Assert.True(right.Position.X > 0);
    }

    [Fact]
    public void Generate_IsDeterministic_ForTheSamePinList()
    {
        LocalPinRef[] pins = [new("P", "85"), new("P", "86"), new("P", "30"), new("P", "87")];

        var first = _generator.Generate(pins);
        var second = _generator.Generate(pins);

        Assert.Equal(first.Graphics, second.Graphics);
        Assert.Equal(first.PinAnchors, second.PinAnchors);
    }

    [Fact]
    public void Generate_PutsAllPinAnchorsOnOrInsideTheBoxGraphic()
    {
        LocalPinRef[] pins = [new("P", "1"), new("P", "2"), new("P", "3"), new("P", "4"), new("P", "5")];

        var symbol = _generator.Generate(pins);

        var box = (Dcad.Core.Library.RectanglePrimitive)Assert.Single(symbol.Graphics);
        var minX = Math.Min(box.Corner1.X, box.Corner2.X);
        var maxX = Math.Max(box.Corner1.X, box.Corner2.X);
        var minY = Math.Min(box.Corner1.Y, box.Corner2.Y);
        var maxY = Math.Max(box.Corner1.Y, box.Corner2.Y);

        foreach (var anchor in symbol.PinAnchors)
        {
            Assert.InRange(anchor.Position.X, minX, maxX);
            Assert.InRange(anchor.Position.Y, minY, maxY);
        }
    }

    [Fact]
    public void Generate_NoPins_ProducesABoxWithNoAnchors()
    {
        var symbol = _generator.Generate([]);

        Assert.Empty(symbol.PinAnchors);
        Assert.Single(symbol.Graphics);
    }
}
