// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>SY-01, SY-02: every symbol of the bundled library follows the drawing standard.</summary>
public sealed class LibrarySymbolsTests
{
    private static readonly LibraryStore Library = LibraryStore.Load(Repo.Libraries);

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

    [Theory]
    [MemberData(nameof(SymbolIds))]
    public void EverySymbol_HasAnEnglishAndAVietnameseName_AndABlock(string id)
    {
        var symbol = Symbol(id);
        Assert.False(string.IsNullOrWhiteSpace(symbol.Names.GetValueOrDefault("en")), $"{id} has no English name");
        Assert.False(string.IsNullOrWhiteSpace(symbol.Names.GetValueOrDefault("vi")), $"{id} has no Vietnamese name");
        Assert.NotNull(symbol.Function);
        Assert.Empty(SymbolValidator.Validate(symbol));
    }

    [Fact]
    public void OnlyTheSymbolsPlacedByADedicatedCommand_AreLeftOutOfThePalette()
    {
        string[] hidden =
        [
            "dcad.iec/ground-chassis", "dcad.iec/ground-earth", "dcad.iec/ground-signal", "dcad.iec/connector-pin",
            "dcad.iec/connector-socket", "dcad.iec/terminal", "dcad.iec/can-node",
        ];

        Assert.Equal(hidden.Order(), Library.Symbols.Where(s => !s.Palette).Select(s => s.Id.Value).Order());
    }

    [Theory]
    [InlineData("dcad.iec/fuse", "Cầu chì", "dcad/protection", "electrical/protection")]
    [InlineData("dcad.iec/lamp", "Bóng đèn", "dcad/loads-lamps", "electrical/loads/lamp")]
    [InlineData("dcad.iec/relay-coil", "Cuộn rơ-le", "dcad/relays-coils", "electrical/relays")]
    [InlineData("dcad.iec/battery", "Ắc quy", "dcad/supply-sources", "electrical/supply/battery")]
    [InlineData("dcad.iec/resistor", "Điện trở", "dcad/discrete-passive", "electrical/electronic/resistor")]
    public void TheNames_AndTheGroupsOfTheBlocks_FollowTheTable(string id, string vi, string group, string startsIn)
    {
        // CR-40: the library places the block's symbols; ADR 0023 §8: a new part of the symbol starts in its block's product group.
        var symbol = Symbol(id);
        Assert.Equal(vi, symbol.Names["vi"]);
        Assert.Equal(group, SymbolGroups.Of(Library).PlaceOf(symbol).Group.Value);
        Assert.Equal(ProductGroupId.Parse(startsIn), ProductGroups.StartingWith(Library, FunctionTypes.ForSymbol(symbol)));
    }

    [Theory]
    [InlineData("resistor", "R")]
    [InlineData("capacitor-polarized", "C")]
    [InlineData("inductor", "L")]
    [InlineData("tvs", "F")]
    [InlineData("diode-zener", "V")]
    [InlineData("contact-nc", "K")]
    [InlineData("relay-coil-diode", "K")]
    [InlineData("contact-power-no", "Q")]
    [InlineData("pressure-switch", "S")]
    [InlineData("battery-disconnect", "S")]
    [InlineData("shunt", "B")]
    [InlineData("sensor-level", "B")]
    [InlineData("motor-bldc", "M")]
    [InlineData("diagnostic-9pin", "X")]
    [InlineData("dc-dc", "T")]
    [InlineData("io-ground", "A")]
    public void ADeviceDrawnFirst_TakesTheLetterTheLibraryGivesItsGroup(string symbol, string prefix) =>
        Assert.Equal(prefix, TagPrefixes.For(Library, FunctionTypes.ForSymbol(Symbol("dcad.iec/" + symbol))));

    [Fact]
    public void ANewVariant_NeverTakesThePlaceOfTheSymbolItsBlockIsDrawnByFirst()
    {
        var document = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);
        SymbolRef? First(string block) => SymbolResolver.SymbolOf(document, Library, new PartFunction { Id = "f", Type = FunctionTypeId.Parse(block), Points = ValueDictionary<string, LocalPinRef>.Empty });

        Assert.Equal("dcad.iec/relay-coil", First("dcad/coil")?.Value);
        Assert.Equal("dcad.iec/solenoid", First("dcad/solenoid")?.Value);
        Assert.Equal("dcad.iec/sensor-2wire", First("dcad/sensor-2wire")?.Value);
        Assert.Equal("dcad.iec/hall-sensor", First("dcad/sensor-3wire")?.Value);
    }

    [Fact]
    public void EveryOneChannelBlock_HasASymbol_ExceptTheTwoOfTheSecondWave()
    {
        var drawn = Library.Symbols.Select(s => s.Function).ToHashSet();
        Assert.Equal(["dcad/io-canfd", "dcad/io-eth"], Library.FunctionTypes.Where(t => t.Io is not null && !drawn.Contains(t.Id)).Select(t => t.Id.Value).Order());
    }

    [Fact]
    public void TheFuse_IsFoundByItsVietnameseKeyword() =>
        Assert.Contains("bảo vệ", Symbol("dcad.iec/fuse").Keywords);

    [Fact]
    public void EveryBundledDevicePart_IsDrawnThroughAMap_OrByTheGeneratorOnPurpose()
    {
        // ADR 0020: a map or the generator, nothing else. Parts drawn only by the generator are listed here on purpose.
        string[] generated = ["generic/bcm-48", "generic/fuse-relay-box-small", "generic/switch-headlamp", "ref/controller-mobile-50"];
        ProductGroupId[] notDrawn = [ProductGroupId.WireType, ProductGroupId.Cable, ProductGroupId.ConnectorHousing, ProductGroupId.Seal, ProductGroupId.Terminal];
        var document = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);
        foreach (var part in Library.Parts.Where(p => !notDrawn.Contains(p.Group) && !generated.Contains(p.Id.Value)))
        {
            Assert.True(SymbolResolver.Roles(document, Library, part).Count > 0, $"{part.Id} has no drawable role");
        }
    }

    [Theory]
    [InlineData("bosch", "B+:B+ D+:D+ W:W")]
    [InlineData("denso", "B+:B IG:IG D+:L S:S")]
    [InlineData("lin", "B+:B+ LIN:LIN")]
    public void TheAlternator_DrawsOnlyThePinsAPartMaps_WithBPlusAlwaysOnTop(string maker, string map)
    {
        // MD-13: one symbol for every alternator; optional pins a part does not map are not drawn, and pins never move.
        var pairs = map.Split(' ').Select(e => e.Split(':')).ToList();
        var part = new Part
        {
            Id = PartId.Parse($"test/alternator-{maker}"),
            Manufacturer = maker,
            Mpn = maker,
            Group = ProductGroupId.Generic,
            ConnectionPoints = [new PortDef { Id = "P", Pins = [.. pairs.Select(e => new PinDef { Id = e[1] })] }],
            Functions =
            [
                new PartFunction
                {
                    Id = "symbol",
                    Type = FunctionTypeId.Parse("dcad/alternator"),
                    Symbol = SymbolRef.Parse("dcad.iec/alternator"),
                    Points = ValueDictionary.Create(pairs.Select(e => new KeyValuePair<string, LocalPinRef>(e[0], new("P", e[1])))),
                },
            ],
        };
        var document = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);
        var library = Symbol("dcad.iec/alternator");

        var drawn = SymbolResolver.Find(document, Library, part, "symbol")!;

        Assert.Equal(pairs.Select(e => e[1]).Order(), drawn.PinAnchors.Select(a => a.Pin.Pin).Order());
        Assert.Equal(new Point2(0, 0), drawn.PinAnchors.Single(a => a.Pin.Pin == pairs[0][1]).Position);
        foreach (var anchor in drawn.PinAnchors)
        {
            var symbolPin = pairs.Single(e => e[1] == anchor.Pin.Pin)[0];
            Assert.Equal(library.Pins.Single(p => p.Id == symbolPin).Position, anchor.Position);
        }

        var hidden = library.Pins.Select(p => p.Id).Except(pairs.Select(e => e[0])).ToHashSet();
        Assert.DoesNotContain(drawn.Graphics, g => g.Pin is { } owner && hidden.Contains(owner));
        Assert.Empty(SymbolValidator.CheckFunctions(part, s => Library.TryGetSymbol(s, out var found) ? found : null));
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
