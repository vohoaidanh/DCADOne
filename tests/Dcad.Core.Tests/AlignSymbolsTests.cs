// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

/// <summary>SE-13: align and distribute by insertion points, which stay on the pin grid; SE-16: a locked symbol stays.</summary>
public sealed class AlignSymbolsTests
{
    /// <summary>The sample's Sym(1) at (50, 50) and Sym(2) at (150, 50), and Sym(3) at (110, 90), Sym(4) at (120, 70).</summary>
    private static ProjectDocument Four() => Build()
        .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(3), DeviceId = D(Lamp1), Position = new(110, 90) }))
        .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(4), DeviceId = D(Lamp1), Position = new(120, 70) }));

    private static readonly int[] AllFour = [1, 2, 3, 4];
    private static readonly int[] FirstThree = [1, 2, 3];

    private static Point2 At(ProjectDocument document, int n) => document.Sheets[S(1)].Symbols[Sym(n)].Position;

    private static AlignSymbols Align(SymbolAlignment how, params int[] symbols) => new(S(1), ValueList.From(symbols.Select(Sym)), how);

    [Fact]
    public void Align_SendsEverySymbolToTheEdge_OrToTheMiddleOnTheGrid()
    {
        var left = Four().Run(Align(SymbolAlignment.Left, 1, 2, 3, 4));
        Assert.All(AllFour, n => Assert.Equal(50, At(left, n).X));
        Assert.Equal(90, At(left, 3).Y); // only the one axis moves

        var right = Four().Run(Align(SymbolAlignment.Right, 1, 2, 3, 4));
        Assert.All(AllFour, n => Assert.Equal(150, At(right, n).X));

        var centre = Four().Run(Align(SymbolAlignment.Centre, 1, 2, 3));
        Assert.All(FirstThree, n => Assert.Equal(100, At(centre, n).X));

        var top = Four().Run(Align(SymbolAlignment.Top, 1, 2, 3, 4));
        Assert.All(AllFour, n => Assert.Equal(90, At(top, n).Y)); // the page's Y runs up

        var bottom = Four().Run(Align(SymbolAlignment.Bottom, 1, 2, 3, 4));
        Assert.All(AllFour, n => Assert.Equal(50, At(bottom, n).Y));

        var middle = Four().Run(Align(SymbolAlignment.Middle, 1, 2, 3, 4));
        Assert.All(AllFour, n => Assert.Equal(70, At(middle, n).Y));
    }

    [Fact]
    public void AMiddleBetweenTwoGridPoints_LandsOnTheGrid()
    {
        var doc = Build().Run(new MoveSymbols(S(1), [Sym(2)], new Point2(2.5, 0))); // Sym(2) at 152.5

        doc = doc.Run(Align(SymbolAlignment.Centre, 1, 2));

        Assert.Equal(0, At(doc, 1).X % 2.5);
        Assert.Equal(At(doc, 1).X, At(doc, 2).X);
    }

    [Fact]
    public void Distribute_SpacesEvenly_BetweenTheTwoOutermost_WhichStay()
    {
        var doc = Four().Run(Align(SymbolAlignment.DistributeHorizontally, 1, 2, 3, 4));

        Assert.Equal(50, At(doc, 1).X);
        Assert.Equal(150, At(doc, 2).X);
        Assert.Equal(82.5, At(doc, 3).X); // a third of the way, on the 2.5 mm grid
        Assert.Equal(117.5, At(doc, 4).X);
        Assert.Equal(90, At(doc, 3).Y); // the other axis is not touched
    }

    [Fact]
    public void DistributeVertically_KeepsTheXOfEachSymbol()
    {
        var doc = Four().Run(Align(SymbolAlignment.DistributeVertically, 1, 3, 4));

        Assert.Equal(50, At(doc, 1).Y);
        Assert.Equal(90, At(doc, 3).Y);
        Assert.Equal(70, At(doc, 4).Y); // already in the middle
        Assert.Equal(120, At(doc, 4).X);
    }

    [Fact]
    public void ALockedSymbol_StaysWhereItIs_ButStillCountsForTheEdge()
    {
        var doc = Four().Run(new SetExtensionData(EntityRef.Of(Sym(2)), SymbolLock.Key, "1"));

        doc = doc.Run(Align(SymbolAlignment.Left, 1, 2, 3, 4));

        Assert.Equal(150, At(doc, 2).X); // locked: stays
        Assert.Equal(50, At(doc, 1).X);
        Assert.Equal(50, At(doc, 3).X); // the others go to the leftmost, which is not the locked one

        var locked = Four().Run(new SetExtensionData(EntityRef.Of(Sym(1)), SymbolLock.Key, "1")).Run(Align(SymbolAlignment.Right, 1, 2));
        Assert.Equal(50, At(locked, 1).X);
        Assert.Equal(150, At(locked, 2).X);
    }

    [Fact]
    public void ManualWiresOfMovedSymbols_GoBackToAuto_AndTheCommandRefusesWhatCannotBeDone()
    {
        var manual = Four().Run(new UpdateWireGraphic(S(1), Four().Sheets[S(1)].WireGraphics[Gr(1)] with
        {
            Routing = WireRouting.Manual,
            Vertices = [new Point2(100, 50)],
        }));
        Assert.Equal(1, AlignSymbols.WiresGoingAuto(manual.Sheets[S(1)], [Sym(1)]));

        var doc = manual.Run(Align(SymbolAlignment.Top, 1, 2, 3));

        Assert.Equal(WireRouting.Auto, doc.Sheets[S(1)].WireGraphics[Gr(1)].Routing);
        Assert.Empty(doc.Sheets[S(1)].WireGraphics[Gr(1)].Vertices);
        manual.Fails(Align(SymbolAlignment.Left, 1), "ALIGN_TOO_FEW");
        manual.Fails(Align(SymbolAlignment.DistributeHorizontally, 1, 2), "ALIGN_TOO_FEW");
        manual.Fails(new AlignSymbols(S(1), [Sym(1), Sym(9)], SymbolAlignment.Left), "SYMBOL_NOT_FOUND");
        Assert.Equal("Align 2 symbols", Align(SymbolAlignment.Left, 1, 2).Description);
        Assert.Equal("Distribute 3 symbols", Align(SymbolAlignment.DistributeVertically, 1, 2, 3).Description);
    }
}
