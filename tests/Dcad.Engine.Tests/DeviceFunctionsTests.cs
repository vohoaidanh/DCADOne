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
    private static ProjectDocument WithDevice(PartId part, params (int Symbol, int Sheet, string? Role, LocalPinRef[] Subset, Point2 At)[] symbols)
    {
        var document = Empty().Run(new AddDevice(NewDevice(1, "K1", part)));
        foreach (var sheet in symbols.Select(s => s.Sheet).Distinct())
        {
            document = document.Run(new AddSheet(NewSheet(sheet, sheet)));
        }

        foreach (var (symbol, sheet, role, subset, at) in symbols)
        {
            document = document.Run(new PlaceSymbol(S(sheet), new SymbolInstance { Id = Sym(symbol), DeviceId = D(1), SymbolId = role, PinSubset = [.. subset], Position = at }));
        }

        return document;
    }

    [Fact]
    public void ARelayWithItsCoilPlaced_HasItsContactFree_WithKindAndPins()
    {
        var document = WithDevice(TestParts.Relay.Id, (1, 1, "coil", [], new Point2(50, 200)));

        var pieces = DeviceFunctions.Of(document, TestParts.Catalog, D(1));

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
    public void ARoleDrawnTwice_IsPlacedTwice()
    {
        var document = WithDevice(TestParts.Relay.Id, (1, 1, "contact", [], new Point2(50, 200)), (2, 2, "contact", [], new Point2(50, 200)));

        var contact = DeviceFunctions.Of(document, TestParts.Catalog, D(1)).Single(p => p.Role == "contact");

        Assert.Equal([1, 2], contact.Placements.Select(p => p.Location.SheetNumber));
    }

    [Fact]
    public void APartWithoutRoles_HasOnePiecePerPin_PlacedBySubsetSymbols()
    {
        var document = WithDevice(
            TestParts.Ecu.Id,
            (1, 1, null, [new("X1", "1"), new("X1", "2")], new Point2(50, 200)),
            (2, 2, null, [new("X1", "5")], new Point2(50, 200)));

        var pieces = DeviceFunctions.Of(document, TestParts.Catalog, D(1));

        Assert.Equal(6, pieces.Count);
        Assert.All(pieces, p => Assert.Null(p.Role));
        Assert.Equal(["1", "2", "5"], pieces.Where(p => !p.IsFree).Select(p => p.Pin!.Value.Pin));
        Assert.Equal(IoKind.HighSideOut, pieces[0].IoKind);
        Assert.Equal("CH1", pieces[0].Channel);
        Assert.Null(pieces[4].IoKind);
    }

    [Fact]
    public void AShowAllSymbol_PlacesEveryPin_AndAnUnplacedDeviceIsAllFree()
    {
        var shown = WithDevice(TestParts.Ecu.Id, (1, 1, null, [], new Point2(50, 200)));
        Assert.All(DeviceFunctions.Of(shown, TestParts.Catalog, D(1)), p => Assert.False(p.IsFree));

        var none = Empty().Run(new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)));
        Assert.All(DeviceFunctions.Of(none, TestParts.Catalog, D(1)), p => Assert.True(p.IsFree));
    }

    [Fact]
    public void AnUnknownDevice_HasNoPieces() =>
        Assert.Empty(DeviceFunctions.Of(Empty(), TestParts.Catalog, D(9)));

    [Fact]
    public void All_GivesEveryDevice() =>
        Assert.Equal([D(1)], DeviceFunctions.All(WithDevice(TestParts.Relay.Id), TestParts.Catalog).Keys);

    private static DeviceFunction Role(FunctionKind kind, bool placed) => new()
    {
        Role = kind.ToString(),
        Kind = kind,
        Pins = [],
        Placements = placed ? [new FunctionPlacement(Sym(1), S(1), new CrossReferences.SheetZone(1, "1A"))] : [],
    };

    [Theory]
    [InlineData("coil co co co", "coil co co", false)]  // three contacts drawn, a two-contact relay
    [InlineData("coil co co", "coil co co co co", true)]
    [InlineData("coil no nc", "coil co co", true)]      // a changeover stands in for an NO or an NC
    [InlineData("coil co", "coil no nc", false)]        // but an NO cannot stand in for a changeover
    [InlineData("coil no no", "coil no co", true)]
    [InlineData("coil no no no", "coil no co", false)]
    public void CanHold_CountsPlacedPiecesKindByKind(string placed, string offered, bool expected)
    {
        static FunctionKind Kind(string k) => k switch { "coil" => FunctionKind.Coil, "no" => FunctionKind.NormallyOpen, "nc" => FunctionKind.NormallyClosed, _ => FunctionKind.Changeover };
        var pieces = placed.Split(' ').Select(k => Role(Kind(k), placed: true)).Append(Role(FunctionKind.Changeover, placed: false));
        var roles = offered.Split(' ').Select(k => Role(Kind(k), placed: false));

        Assert.Equal(expected, DeviceFunctions.CanHold(pieces, roles));
    }

    [Fact]
    public void RolesOf_GivesThePartsRolesWithTheirKinds() =>
        Assert.Equal([FunctionKind.Coil, FunctionKind.Changeover], DeviceFunctions.RolesOf(Empty(), TestParts.Catalog, TestParts.Relay).Select(r => r.Kind));
}
