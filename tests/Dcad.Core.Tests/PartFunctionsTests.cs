// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>ADR 0023 §2 (step P4): a part's functions have a type whose points they name, and a symbol of that type.</summary>
public sealed class PartFunctionsTests
{
    private static readonly FunctionDefinition CoilType = new() { Id = FunctionTypeId.Parse("dcad/coil"), Points = ["A1", "A2"], Properties = ["coilVoltage", "coilCode"] };

    private static readonly AttributeDef[] Fields =
    [
        new("coilVoltage", AttributeKind.Number) { Quantity = "voltage" },
        new("coilCode", AttributeKind.Text),
    ];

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
    public void AFunctionsValues_AreTheBlocksFields_AndANumberIsStoredInItsBaseUnit()
    {
        PartFunction With(params (string Key, string Value)[] values) =>
            CoilOf(("A1", "86"), ("A2", "85")) with { Values = ValueDictionary.Create(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value))) };

        var good = TestParts.Relay with { Functions = [With(("coilVoltage", "12"), ("coilCode", "B"))] };
        var unknown = TestParts.Relay with { Functions = [With(("ratedCurrentNO", "40"))] };
        var notANumber = TestParts.Relay with { Functions = [With(("coilVoltage", "12 V"))] };

        Assert.Empty(FunctionTypes.CheckPart(good, Find, Fields));
        Assert.Equal(["PART_FUNCTION_VALUE_UNKNOWN"], FunctionTypes.CheckPart(unknown, Find, Fields).Select(e => e.Code));
        Assert.Equal(["PART_FUNCTION_VALUE_INVALID"], FunctionTypes.CheckPart(notANumber, Find, Fields).Select(e => e.Code));
        Assert.Empty(FunctionTypes.CheckPart(notANumber, Find));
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

    private static readonly FunctionDefinition LinkedCoil = CoilType with { Links = [new FunctionLink("A1", "A2", InternalLinkKind.Coil)] };

    private static readonly FunctionDefinition DigitalIn = new() { Id = FunctionTypeId.Parse("dcad/io-di"), Points = ["IN"], Io = IoKind.DigitalIn };

    private static readonly FunctionDefinition PwmOut = new() { Id = FunctionTypeId.Parse("dcad/io-pwm"), Points = ["OUT"], Io = IoKind.PwmOut };

    private static FunctionDefinition? FindAll(FunctionTypeId id) => new[] { LinkedCoil, DigitalIn, PwmOut }.FirstOrDefault(t => t.Id == id);

    [Fact]
    public void APartLinkABlockGives_IsReported_ABridgeIsNot()
    {
        var coil = CoilOf(("A1", "86"), ("A2", "85"));
        var repeated = TestParts.Relay with { Functions = [coil], InternalLinks = [new InternalLink(new("P", "85"), new("P", "86"), InternalLinkKind.Coil)] };
        var bridge = TestParts.Relay with { Functions = [coil], InternalLinks = [new InternalLink(new("P", "30"), new("P", "87"), InternalLinkKind.Short)] };

        Assert.Equal(["PART_LINK_FROM_FUNCTION"], FunctionTypes.CheckPart(repeated, FindAll).Select(e => e.Code));
        Assert.Empty(FunctionTypes.CheckPart(bridge, FindAll));
    }

    [Fact]
    public void AnAlternative_MustTakeTheFunctionsPoints()
    {
        static PartFunction Channel(params string[] alternatives) => new()
        {
            Id = "ch1",
            Type = PwmOut.Id,
            Name = "OUT_LS_01",
            Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("OUT", new("P", "85"))]),
            Alternatives = [.. alternatives.Select(FunctionTypeId.Parse)],
        };

        var wrong = TestParts.Relay with { Functions = [Channel("dcad/io-di")] };
        var unknown = TestParts.Relay with { Functions = [Channel("x/nothing")] };
        var good = TestParts.Relay with { Functions = [Channel("dcad/io-pwm")] };

        Assert.Equal(["PART_FUNCTION_ALTERNATIVE_POINTS"], FunctionTypes.CheckPart(wrong, FindAll).Select(e => e.Code));
        Assert.Equal(["PART_FUNCTION_TYPE_UNKNOWN"], FunctionTypes.CheckPart(unknown, FindAll).Select(e => e.Code));
        Assert.Empty(FunctionTypes.CheckPart(good, FindAll));
    }

    [Fact]
    public void APartsListedFunctions_AreItsFunctions()
    {
        var part = TestParts.Relay with { Functions = [CoilOf(("A1", "86"), ("A2", "85"))] };

        Assert.Equal(part.Functions, PartFunctions.Of(part, _ => null, FindAll));
    }

    [Fact]
    public void APartWithNoFunctionList_HasItsGroupsOneBlock_WhenThePinsAreAsMany()
    {
        var lamps = new ProductGroup { Id = ProductGroupId.Parse("electrical/loads/lamps"), Functions = [LinkedCoil.Id] };
        var two = new Part
        {
            Id = PartId.Parse("t/lamp"),
            Manufacturer = "T",
            Mpn = "L",
            Group = lamps.Id,
            Properties = ValueDictionary.Create([new KeyValuePair<string, string>("coilVoltage", "12"), new("ipRating", "IP54")]),
            ConnectionPoints = [new PortDef { Id = "X1", Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
        };
        ProductGroup? Group(ProductGroupId id) => id == lamps.Id ? lamps : null;

        var only = Assert.Single(PartFunctions.Of(two, Group, FindAll));
        Assert.Equal("coil", only.Id);
        Assert.Equal(LinkedCoil.Id, only.Type);
        Assert.Equal(new LocalPinRef("X1", "1"), only.Points["A1"]);
        Assert.Equal(new LocalPinRef("X1", "2"), only.Points["A2"]);
        Assert.Equal(["coilVoltage"], only.Values.Keys); // the block's fields only, not the whole item's
        Assert.Null(only.Symbol);
        Assert.Equal([new InternalLink(new("X1", "1"), new("X1", "2"), InternalLinkKind.Coil)], PartFunctions.Links([only], FindAll));

        var three = two with { ConnectionPoints = [new PortDef { Id = "X1", Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }, new PinDef { Id = "3" }] }] };
        Assert.Empty(PartFunctions.Of(three, Group, FindAll));
        var twoBlocks = lamps with { Functions = [LinkedCoil.Id, DigitalIn.Id] };
        Assert.Empty(PartFunctions.Of(two, id => id == lamps.Id ? twoBlocks : null, FindAll));
    }

    [Fact]
    public void AGroupBelowTheStartingGroup_TakesItsParentsBlock()
    {
        var loads = new ProductGroup { Id = ProductGroupId.Parse("electrical/loads"), Functions = [LinkedCoil.Id] };

        Assert.Equal(LinkedCoil.Id, PartFunctions.StartingBlock(ProductGroupId.Parse("electrical/loads/lamps"), id => id == loads.Id ? loads : null));
    }

    [Fact]
    public void APartsKind_IsItsHarnessSection_AndMustFitItsGroup()
    {
        var electrical = new ProductGroup { Id = ProductGroupId.Parse("electrical"), Kind = PartKind.Device };
        var housing = new ProductGroup { Id = ProductGroupId.ConnectorHousing, Kind = PartKind.Housing };
        var harness = new ProductGroup { Id = ProductGroupId.Parse("electrical/harness"), Kind = PartKind.Accessory };
        var relays = new ProductGroup { Id = ProductGroupId.Relay };
        var catalog = new InMemoryPartCatalog([], productGroups: [electrical, harness, housing, relays]);

        Assert.Equal(PartKind.Housing, PartKinds.SectionKind(TestParts.Housing2));
        Assert.Equal(PartKind.Device, PartKinds.SectionKind(TestParts.Relay));
        Assert.Empty(PartKinds.Check(TestParts.Relay with { Group = ProductGroupId.Relay }, catalog));
        Assert.Empty(PartKinds.Check(TestParts.Housing2 with { Group = ProductGroupId.ConnectorHousing }, catalog));
        Assert.Empty(PartKinds.Check(TestParts.Relay with { Group = harness.Id }, catalog)); // an accessory has no section
        Assert.Equal(["PART_KIND_GROUP"], PartKinds.Check(TestParts.Relay with { Group = ProductGroupId.ConnectorHousing }, catalog).Select(e => e.Code));
        Assert.Equal(["PART_KIND_GROUP"], PartKinds.Check(TestParts.Housing2 with { Group = ProductGroupId.Relay }, catalog).Select(e => e.Code));
        Assert.Equal(["PART_GROUP_UNKNOWN"], PartKinds.Check(TestParts.Relay with { Group = ProductGroupId.Parse("electrical/nothing") }, catalog).Select(e => e.Code));
    }
}
