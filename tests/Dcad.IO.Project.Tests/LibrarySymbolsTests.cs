// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>SY-01, SY-02: every symbol of the bundled library follows the drawing standard.</summary>
public sealed class LibrarySymbolsTests
{
    private static readonly LibraryStore Library = LibraryStore.Load([Repo.Library]);

    public static TheoryData<string> SymbolIds => new(Library.Symbols.Select(s => s.Id.Value));

    private static LibrarySymbol Symbol(string id) => Library.TryGetSymbol(SymbolRef.Parse(id), out var symbol) ? symbol : throw new InvalidOperationException(id);

    [Fact]
    public void TheLibrary_LoadsWithoutIssues_AndHasTheFullSet()
    {
        Assert.Empty(Library.Issues);
        Assert.True(Library.Symbols.Count() >= 25);
    }

    [Theory]
    [MemberData(nameof(SymbolIds))]
    public void TheFirstPin_IsTheInsertionPoint(string id) =>
        Assert.Equal(new Point2(0, 0), Symbol(id).Pins[0].Position);

    [Theory]
    [MemberData(nameof(SymbolIds))]
    public void EveryPin_LiesOnTheGrid_AndIsDistinct(string id)
    {
        var symbol = Symbol(id);
        Assert.Equal(symbol.Pins.Count, symbol.Pins.Select(p => p.Position).Distinct().Count());
        Assert.All(symbol.Pins, p =>
        {
            Assert.Equal(0, p.Position.X % 2.5, 6);
            Assert.Equal(0, p.Position.Y % 2.5, 6);
        });
    }

    [Theory]
    [MemberData(nameof(SymbolIds))]
    public void EveryPin_LeavesThroughAStubInItsDirection(string id)
    {
        var symbol = Symbol(id);
        var lines = symbol.Graphics.OfType<LinePrimitive>().ToList();
        Assert.All(symbol.Pins, p =>
        {
            var inward = p.Outward switch
            {
                Direction.Left => new Point2(1, 0),
                Direction.Right => new Point2(-1, 0),
                Direction.Up => new Point2(0, -1),
                _ => new Point2(0, 1),
            };
            Assert.Contains(lines, l => Leaves(l.From, l.To, p.Position, inward) || Leaves(l.To, l.From, p.Position, inward));
            Assert.Contains(lines, l => IsStub(l.From, l.To, p.Position) || IsStub(l.To, l.From, p.Position));
        });
    }

    [Theory]
    [MemberData(nameof(SymbolIds))]
    public void EverySymbol_IsDescribed_AndSaysWhereItsTagGoes(string id)
    {
        var symbol = Symbol(id);
        Assert.Contains(symbol.Anchors, a => a.Name == SymbolAnchorNames.Tag);
        Assert.NotEmpty(symbol.Description);
    }

    [Fact]
    public void TheStandardDefaults_NameSymbolsTheLibraryHas_WithTwoPins()
    {
        foreach (var (_, roles) in DrawingSettings.StandardDefaultSymbols)
        {
            var symbol = Symbol(Assert.Single(roles).Symbol.Value);
            Assert.Equal(2, symbol.Pins.Count);
        }
    }

    [Fact]
    public void TheBundledRelay_DrawsCoilAndContactThroughMaps()
    {
        Assert.True(Library.TryGetPart(PartId.Parse("generic/micro-relay-5pin"), out var relay));
        var document = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);

        Assert.Equal(["coil", "contact"], SymbolResolver.Roles(document, Library, relay));
        var coil = SymbolResolver.Find(document, Library, relay, "coil")!;
        Assert.Equal(["86", "85"], coil.PinAnchors.Select(a => a.Pin.Pin));
        var contact = SymbolResolver.Find(document, Library, relay, "contact")!;
        Assert.Equal(["30", "87a", "87"], contact.PinAnchors.Select(a => a.Pin.Pin));
    }

    [Fact]
    public void TheBundledBattery_DrawsItsPlusOnThePositivePost_ThroughAMap()
    {
        Assert.True(Library.TryGetPart(PartId.Parse("generic/battery-12v-60ah"), out var battery));
        var document = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);

        var symbol = SymbolResolver.Find(document, Library, battery, "symbol")!;

        Assert.Equal(["POS", "NEG"], symbol.PinAnchors.Select(a => a.Pin.Port));
        Assert.Equal(new Point2(0, 0), symbol.PinAnchors[0].Position);
    }

    [Fact]
    public void TheStandardDefaults_LeaveOutPolarisedParts()
    {
        // Pins taken in order can swap a battery's + and -, so a battery needs its own map like a relay.
        Assert.False(DrawingSettings.StandardDefaultSymbols.ContainsKey(PartCategory.Battery));
    }

    private static bool IsStub(Point2 end, Point2 other, Point2 pin) =>
        end == pin && Math.Abs(Math.Abs(other.X - end.X) + Math.Abs(other.Y - end.Y) - 2.5) < 1e-9;

    private static bool Leaves(Point2 end, Point2 other, Point2 pin, Point2 inward)
    {
        if (end != pin)
        {
            return false;
        }

        var dx = other.X - end.X;
        var dy = other.Y - end.Y;
        return (dx * inward.X) + (dy * inward.Y) > 0 && Math.Abs((dx * inward.Y) - (dy * inward.X)) < 1e-9;
    }
}
