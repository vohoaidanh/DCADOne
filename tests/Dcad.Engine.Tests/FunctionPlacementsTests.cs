// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Devices;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>MD-01: the pieces of a device, placed or free, with where they are drawn.</summary>
public sealed class DeviceFunctionsTests
{
    private static ProjectDocument WithDevice(PartId part, params (int Symbol, int Sheet, string? Role, Point2 At)[] symbols)
    {
        var document = Empty().Run(new AddDevice(NewDevice(1, "K1", part)));
        foreach (var sheet in symbols.Select(s => s.Sheet).Distinct())
        {
            document = document.Run(new AddSheet(NewSheet(sheet, sheet)));
        }

        foreach (var (symbol, sheet, role, at) in symbols)
        {
            document = document.Run(new PlaceSymbol(S(sheet), new SymbolInstance { Id = Sym(symbol), DeviceId = D(1), Function = role, Position = at }));
        }

        return document;
    }

    [Fact]
    public void ARelayWithItsCoilPlaced_HasItsContactFree_WithKindAndPins()
    {
        var document = WithDevice(TestParts.Relay.Id, (1, 1, "coil", new Point2(50, 200)));

        var pieces = FunctionPlacements.Of(document, TestParts.Catalog, D(1));

        Assert.Equal(["coil", "contact"], pieces.Select(p => p.Role));
        var coil = pieces[0];
        Assert.Equal(FunctionKind.Coil, coil.Kind);
        Assert.Equal("85-86", coil.PinText);
        var placed = Assert.Single(coil.Placements);
        Assert.Equal(Sym(1), placed.Symbol);
        Assert.Equal(1, placed.Location.SheetNumber);
        var contact = pieces[1];
        Assert.True(contact.IsFree);
        Assert.Equal(FunctionKind.Changeover, contact.Kind);
        Assert.Equal("30-87-87a", contact.PinText);
    }

    [Fact]
    public void APiecesType_KindAndMain_ComeFromItsBlock()
    {
        // P7 (ADR 0023 §8): the block says coil / contact and main - never the part's links between the piece's pins.
        var pieces = FunctionPlacements.Of(WithDevice(TestParts.Relay.Id), TestParts.Catalog, D(1));

        Assert.Equal([TestParts.Coil.Id, TestParts.Changeover.Id], pieces.Select(p => p.Type));
        Assert.Equal([true, false], pieces.Select(p => p.IsMain));

        var linkedBox = TestParts.Relay with
        {
            Id = PartId.Parse("test/linked-box"),
            Functions = [.. TestParts.Relay.Functions.Select(f => f with { Type = FunctionTypes.BlackBox, Symbol = null })],
            InternalLinks = [new InternalLink(new("P", "85"), new("P", "86"), InternalLinkKind.Coil)],
        };
        var catalog = new InMemoryPartCatalog([linkedBox], [], functionTypes: TestParts.Catalog.FunctionTypes);
        var boxes = FunctionPlacements.RolesOf(Empty(), catalog, linkedBox);
        Assert.All(boxes, p => Assert.Equal(FunctionKind.Other, p.Kind));
        Assert.All(boxes, p => Assert.False(p.IsMain));
    }

    [Fact]
    public void AShowAllSymbol_PlacesEveryPinNoFunctionHolds_AndAnUnplacedDeviceIsAllFree()
    {
        // The ECU's channels are functions (ADR 0023 §8), placed only by symbols of them; its other pins by the box.
        var shown = WithDevice(TestParts.Ecu.Id, (1, 1, null, new Point2(50, 200)));
        var pieces = FunctionPlacements.Of(shown, TestParts.Catalog, D(1));
        Assert.All(pieces.Where(p => p.Role is null), p => Assert.False(p.IsFree));
        Assert.All(pieces.Where(p => p.Role is not null), p => Assert.True(p.IsFree));

        var none = Empty().Run(new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)));
        Assert.All(FunctionPlacements.Of(none, TestParts.Catalog, D(1)), p => Assert.True(p.IsFree));
    }

    [Fact]
    public void AnUnknownDevice_HasNoPieces() =>
        Assert.Empty(FunctionPlacements.Of(Empty(), TestParts.Catalog, D(9)));

    [Fact]
    public void All_GivesEveryDevice() =>
        Assert.Equal([D(1)], FunctionPlacements.All(WithDevice(TestParts.Relay.Id), TestParts.Catalog).Keys);

    // A role piece named by a short code: its kind, and a block of its own (lamp and horn are both "other").
    private static FunctionPlacement Role(string code, bool placed, params string[] alternatives) => new()
    {
        Role = code,
        Type = FunctionTypeId.Parse($"test/{code}"),
        Alternatives = [.. alternatives.Select(a => FunctionTypeId.Parse($"test/{a}"))],
        Kind = code switch { "coil" => FunctionKind.Coil, "no" => FunctionKind.NormallyOpen, "nc" => FunctionKind.NormallyClosed, "co" => FunctionKind.Changeover, _ => FunctionKind.Other },
        Pins = [],
        Placements = placed ? [new FunctionLocation(Sym(1), S(1), new CrossReferences.SheetZone(1, "1A"))] : [],
    };

    [Theory]
    [InlineData("coil co co co", "coil co co", false)]  // three contacts drawn, a two-contact relay
    [InlineData("coil co co", "coil co co co co", true)]
    [InlineData("coil no nc", "coil co co", true)]      // a changeover stands in for an NO or an NC
    [InlineData("coil co", "coil no nc", false)]        // but an NO cannot stand in for a changeover
    [InlineData("coil no no", "coil no co", true)]
    [InlineData("coil no no no", "coil no co", false)]
    [InlineData("lamp", "horn", false)]                 // P7: the same kind is not enough, the block must be the same
    [InlineData("lamp horn", "horn lamp", true)]
    public void CanHold_GivesEveryPlacedPieceARoleOfItsBlock(string placed, string offered, bool expected)
    {
        var pieces = placed.Split(' ').Select(k => Role(k, placed: true)).Append(Role("co", placed: false));
        var roles = offered.Split(' ').Select(k => Role(k, placed: false));

        Assert.Equal(expected, FunctionPlacements.CanHold(pieces, roles));
    }

    [Fact]
    public void CanHold_TakesARoleThatAllowsTheBlock()
    {
        // ADR 0023 invariant 2: a part function may list alternatives (an ECU output that is high-side or PWM).
        Assert.True(FunctionPlacements.CanHold([Role("pwm", placed: true)], [Role("hs", placed: false, "pwm")]));
        Assert.False(FunctionPlacements.CanHold([Role("pwm", placed: true)], [Role("hs", placed: false)]));
    }

    [Fact]
    public void RolesOf_GivesThePartsRolesWithTheirKinds() =>
        Assert.Equal([FunctionKind.Coil, FunctionKind.Changeover], FunctionPlacements.RolesOf(Empty(), TestParts.Catalog, TestParts.Relay).Select(r => r.Kind));
}
