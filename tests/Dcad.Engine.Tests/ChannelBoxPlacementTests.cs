// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using Dcad.Engine.Devices;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>CR-50: the derived data reads a channel box as the pieces it draws.</summary>
public sealed class ChannelBoxPlacementTests
{
    private static SymbolInstance Box(int n, int device, double x, params string[] functions) =>
        new() { Id = Sym(n), DeviceId = D(device), Position = new Point2(x, 150), Box = [.. functions.Select(f => new BoxFunction(f))] };

    private static ProjectDocument TwoPages() => Empty()
        .Run(new AddDevice(NewDevice(1, "A1", TestParts.Ecu.Id)))
        .Run(new AddSheet(NewSheet(1, 1)))
        .Run(new AddSheet(NewSheet(2, 2)));

    [Fact]
    public void EveryFunctionOfABox_IsPlacedWhereTheBoxIs()
    {
        var document = TwoPages().Run(new PlaceBox(S(1), Box(1, 1, 60, "out1", "can")));
        var pieces = FunctionPlacements.Of(document, TestParts.Catalog, D(1)).Where(p => p.Role is not null).ToDictionary(p => p.Role!);

        Assert.Equal(Sym(1), Assert.Single(pieces["out1"].Placements).Symbol);
        Assert.Equal(Sym(1), Assert.Single(pieces["can"].Placements).Symbol);
        Assert.True(pieces["out2"].IsFree);
    }

    [Fact]
    public void TwoBoxesOfADevice_NameEachOthersPlace()
    {
        var document = TwoPages()
            .Run(new PlaceBox(S(1), Box(1, 1, 60, "out1")))
            .Run(new PlaceBox(S(2), Box(2, 1, 300, "out2", "can")));

        var references = CrossReferenceBuilder.Build(document, TestParts.Catalog).DeviceReferences.ToDictionary(r => r.SymbolInstance);

        Assert.Equal(2, Assert.Single(references[Sym(1)].Others).SheetNumber);
        Assert.Equal(1, Assert.Single(references[Sym(2)].Others).SheetNumber);
    }

    [Fact]
    public void ABox_JoinsAnotherDeviceOfThePart_OnlyWhereItsChannelsAreFree()
    {
        var document = TwoPages()
            .Run(new AddDevice(NewDevice(2, "A2", TestParts.Ecu.Id)))
            .Run(new PlaceBox(S(1), Box(1, 1, 60, "out1")))
            .Run(new PlaceBox(S(2), Box(2, 2, 60, "out2", "can")));

        var join = PartMatch.ForJoin(document, TestParts.Catalog, S(2), Sym(2), D(1));
        Assert.NotNull(join);
        var joined = document.Run(new JoinSymbolToDevice(S(2), Sym(2), D(1), join.Value.Role, join.Value.PinMap));
        Assert.Equal(["out2", "can"], joined.Sheets[S(2)].Symbols[Sym(2)].Functions);
        Assert.DoesNotContain(D(2), joined.Devices.Keys); // nothing was left on it

        var taken = document.Run(new PlaceSymbol(S(1), Box(3, 1, 200, "out2")));
        Assert.Null(PartMatch.ForJoin(taken, TestParts.Catalog, S(2), Sym(2), D(1)));
    }
}
