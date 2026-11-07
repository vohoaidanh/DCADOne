// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

/// <summary>SE-07, SE-08: a group turns about its centre, and the Manual wires between its symbols turn with it.</summary>
public sealed class TurnSymbolsTests
{
    private static readonly Point2 Centre = new(100, 50);

    /// <summary>The sample's two symbols joined by Gr(1), as a Manual drawing with two vertices.</summary>
    private static ProjectDocument Manual() => Build().Run(new UpdateWireGraphic(S(1), Build().Sheets[S(1)].WireGraphics[Gr(1)] with
    {
        Routing = WireRouting.Manual,
        Vertices = [new Point2(80, 50), new Point2(80, 70)],
    }));

    private static SymbolInstance Symbol(ProjectDocument document, int n) => document.Sheets[S(1)].Symbols[Sym(n)];

    [Fact]
    public void ARotatedGroup_TurnsAboutItsCentre_EverySymbolTurnsToo()
    {
        var doc = Build().Run(new TurnSymbols(S(1), [Sym(1), Sym(2)], Centre, Rotation.R90));

        Assert.Equal(new Point2(100, 0), Symbol(doc, 1).Position); // 50 to the left of the centre goes below it
        Assert.Equal(new Point2(100, 100), Symbol(doc, 2).Position);
        Assert.Equal(Rotation.R90, Symbol(doc, 1).Rotation);
        Assert.Equal(Rotation.R90, Symbol(doc, 2).Rotation);
    }

    [Fact]
    public void OneSymbol_TurnedAboutItsOwnInsertionPoint_StaysWhereItIs()
    {
        var at = Symbol(Build(), 1).Position;

        var doc = Build().Run(new TurnSymbols(S(1), [Sym(1)], at, Rotation.R270));

        Assert.Equal(at, Symbol(doc, 1).Position);
        Assert.Equal(Rotation.R270, Symbol(doc, 1).Rotation);
    }

    [Fact]
    public void AMirroredGroup_SwapsSidesAcrossTheCentre_AndEachSymbolFlips()
    {
        var doc = Build().Run(new TurnSymbols(S(1), [Sym(1), Sym(2)], Centre, Rotation.R0, Mirror: true));

        Assert.Equal(new Point2(150, 50), Symbol(doc, 1).Position);
        Assert.Equal(new Point2(50, 50), Symbol(doc, 2).Position);
        Assert.True(Symbol(doc, 1).Mirrored);
        Assert.True(Symbol(doc, 2).Mirrored);
    }

    [Fact]
    public void MirroringATurnedSymbol_FlipsItsTurn_SoItLooksMirroredAcrossTheVerticalLine()
    {
        var at = Symbol(Build(), 1).Position;
        var doc = Build().Run(new TurnSymbols(S(1), [Sym(1)], at, Rotation.R90))
            .Run(new TurnSymbols(S(1), [Sym(1)], at, Rotation.R0, Mirror: true));

        Assert.Equal(Rotation.R270, Symbol(doc, 1).Rotation);
        Assert.True(Symbol(doc, 1).Mirrored);
    }

    [Fact]
    public void AManualWireBetweenTheTurnedSymbols_TurnsWithThem()
    {
        var doc = Manual().Run(new TurnSymbols(S(1), [Sym(1), Sym(2)], Centre, Rotation.R90));

        var wire = doc.Sheets[S(1)].WireGraphics[Gr(1)];
        Assert.Equal(WireRouting.Manual, wire.Routing);
        Assert.Equal([new Point2(100, 30), new Point2(80, 30)], wire.Vertices.ToList()); // (-20, 0) and (-20, 20) about the centre
    }

    [Fact]
    public void AManualWireWithOneEndOnATurnedSymbol_GoesBackToAuto()
    {
        var before = Manual();
        Assert.Equal(1, TurnSymbols.WiresGoingAuto(before.Sheets[S(1)], [Sym(1)]));
        Assert.Equal(0, TurnSymbols.WiresGoingAuto(before.Sheets[S(1)], [Sym(1), Sym(2)]));

        var doc = before.Run(new TurnSymbols(S(1), [Sym(1)], Symbol(before, 1).Position, Rotation.R90));

        var wire = doc.Sheets[S(1)].WireGraphics[Gr(1)];
        Assert.Equal(WireRouting.Auto, wire.Routing);
        Assert.Empty(wire.Vertices);
    }

    [Fact]
    public void MovingSymbolsByProperties_KeepsManualWiresFromBeingLeftBehind()
    {
        var both = Manual().Run(new MoveSymbols(S(1), [Sym(1), Sym(2)], new Point2(10, 0)));
        Assert.Equal([new Point2(90, 50), new Point2(90, 70)], both.Sheets[S(1)].WireGraphics[Gr(1)].Vertices.ToList());

        var one = Manual().Run(new MoveSymbols(S(1), [Sym(1)], new Point2(10, 0)));
        Assert.Equal(WireRouting.Auto, one.Sheets[S(1)].WireGraphics[Gr(1)].Routing);
        Assert.Empty(one.Sheets[S(1)].WireGraphics[Gr(1)].Vertices);
    }

    [Fact]
    public void TurningSymbols_HasADescription_AndRefusesWhatIsNotThere()
    {
        Assert.Equal("Rotate 2 symbols", new TurnSymbols(S(1), [Sym(1), Sym(2)], Centre, Rotation.R90).Description);
        Assert.Equal("Mirror symbol", new TurnSymbols(S(1), [Sym(1)], Centre, Rotation.R0, Mirror: true).Description);
        Build().Fails(new TurnSymbols(S(1), [Sym(9)], Centre, Rotation.R90), "SYMBOL_NOT_FOUND");
        Build().Fails(new TurnSymbols(S(9), [Sym(1)], Centre, Rotation.R90), "SHEET_NOT_FOUND");
    }
}
