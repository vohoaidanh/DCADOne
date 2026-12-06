// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>ADR 0023 §2 (step P4): a part's functions have a type whose points they name, and a symbol of that type.</summary>
public sealed class PartFunctionsTests
{
    private static readonly FunctionDefinition CoilType = new() { Id = FunctionTypeId.Parse("dcad/coil"), Points = ["A1", "A2"] };

    private static readonly LibrarySymbol Coil = TestParts.RelayCoil with
    {
        Function = CoilType.Id,
        Pins = [new LibrarySymbolPin("A1", new(0, 0), Direction.Left), new LibrarySymbolPin("A2", new(10, 0), Direction.Right)],
    };

    private static PartFunction CoilOf(params (string Point, string Pin)[] points) => new()
    {
        Id = "coil",
        Type = CoilType.Id,
        Symbol = Coil.Id,
        Points = ValueDictionary.Create(points.Select(p => new KeyValuePair<string, LocalPinRef>(p.Point, new("P", p.Pin)))),
    };

    private static FunctionDefinition? Find(FunctionTypeId id) => id == CoilType.Id ? CoilType : null;

    [Fact]
    public void AFunctionThatNamesItsTypesPoints_IsValid()
    {
        var part = TestParts.Relay with { Functions = [CoilOf(("A1", "86"), ("A2", "85"))] };

        Assert.Empty(FunctionTypes.CheckPart(part, Find));
        Assert.Empty(SymbolValidator.CheckFunctions(part, _ => Coil));
    }

    [Fact]
    public void AnUnknownType_OrPointsTheTypeDoesNotHave_AreReported()
    {
        var unknown = TestParts.Relay with { Functions = [CoilOf(("A1", "86"), ("A2", "85")) with { Type = FunctionTypeId.Parse("x/nothing") }] };
        var wrongPoints = TestParts.Relay with { Functions = [CoilOf(("A1", "86"), ("B", "85"))] };

        Assert.Equal(["PART_FUNCTION_TYPE_UNKNOWN"], FunctionTypes.CheckPart(unknown, Find).Select(e => e.Code));
        Assert.Equal(["PART_FUNCTION_POINTS_TYPE"], FunctionTypes.CheckPart(wrongPoints, Find).Select(e => e.Code));
    }

    [Fact]
    public void ASymbolOfAnotherType_IsReported()
    {
        var part = TestParts.Relay with { Functions = [CoilOf(("A1", "86"), ("A2", "85"))] };
        var lamp = Coil with { Function = FunctionTypeId.Parse("dcad/lamp") };

        Assert.Contains(SymbolValidator.CheckFunctions(part, _ => lamp), e => e.Code == "PART_FUNCTION_SYMBOL_TYPE");
        Assert.DoesNotContain(SymbolValidator.CheckFunctions(part, _ => Coil with { Function = null }), e => e.Code == "PART_FUNCTION_SYMBOL_TYPE");
    }

    [Fact]
    public void ABuiltInType_IsFoundToo()
    {
        var splice = TestParts.Relay with
        {
            Functions = [new PartFunction { Id = "x", Type = FunctionTypes.Splice, Symbol = Coil.Id, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", "85")), new("2", new("P", "86"))]) }],
        };

        Assert.Empty(FunctionTypes.CheckPart(splice, Find));
    }
}
