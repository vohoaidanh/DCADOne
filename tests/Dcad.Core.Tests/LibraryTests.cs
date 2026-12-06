// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

public sealed class LibraryTests
{
    [Fact]
    public void DynamicPorts_ExposePinsOneToN()
    {
        var splice = BuiltInParts.All.Single(p => p.Id == BuiltInParts.Splice);

        Assert.Equal(["1", "2", "3"], PartPins.Enumerate(splice, 3).Select(p => p.Pin).ToArray());
        Assert.True(PartPins.Contains(splice, new("P", "3"), 3));
        Assert.False(PartPins.Contains(splice, new("P", "4"), 3));
        Assert.False(PartPins.Contains(splice, new("P", "03"), 3));
        Assert.False(PartPins.Contains(splice, new("P", "x"), 3));
        Assert.False(PartPins.Contains(splice, new("Q", "1"), 3));
        Assert.Null(PartPins.FindPinDef(splice, new("P", "1")));
    }

    [Fact]
    public void Splice_IsShortedInStar()
    {
        var splice = BuiltInParts.All.Single(p => p.Id == BuiltInParts.Splice);

        var links = PartPins.EffectiveInternalLinks(splice, 3).ToList();

        Assert.Equal(2, links.Count);
        Assert.All(links, l => Assert.Equal(InternalLinkKind.Short, l.Kind));
        Assert.All(links, l => Assert.Equal("1", l.A.Pin));
    }

    [Fact]
    public void InlineConnector_ShortsMaleAndFemaleByIndex()
    {
        var inline = BuiltInParts.All.Single(p => p.Id == BuiltInParts.InlineConnector);

        var links = PartPins.EffectiveInternalLinks(inline, 2).ToList();

        Assert.Equal([new InternalLink(new("M", "1"), new("F", "1"), InternalLinkKind.Short), new InternalLink(new("M", "2"), new("F", "2"), InternalLinkKind.Short)], links);
    }

    [Fact]
    public void DeclaredPins_AndLinks()
    {
        Assert.Equal(5, PartPins.Enumerate(TestParts.Relay, 0).Count());
        Assert.True(PartPins.Contains(TestParts.Relay, new("P", "87a"), 0));
        Assert.Equal(PinFunction.Ground, PartPins.FindPinDef(TestParts.Lamp, new("X1", "2"))!.Function);
        Assert.Equal(3, PartPins.EffectiveInternalLinks(TestParts.Relay, 0).Count());
        Assert.Equal(["coil", "contact"], TestParts.Relay.Functions.Select(m => m.Id));
    }

    [Fact]
    public void PartPins_Fixed_ListsEveryDeclaredPinWithItsDefinition_AndPortCountCountsPorts()
    {
        var ecu = TestParts.Ecu;
        var splice = BuiltInParts.All.Single(p => p.Id == BuiltInParts.Splice);

        Assert.Equal(PartPins.Enumerate(ecu, 0), PartPins.Fixed(ecu).Select(p => p.Pin));
        Assert.All(PartPins.Fixed(ecu), p => Assert.Same(PartPins.FindPinDef(ecu, p.Pin), p.Definition));
        Assert.Empty(PartPins.Fixed(splice));
        Assert.Equal(ecu.ConnectionPoints.Count, PartPins.PortCount(ecu));
    }

    [Fact]
    public void BuiltInParts_AreCompleteAndValid()
    {
        Assert.All(BuiltInParts.All, p =>
        {
            var report = PartValidator.Validate(p);
            Assert.True(report.IsValid, string.Join("; ", report.Errors));
            Assert.Equal(p.Completeness, report.Completeness);
        });
        Assert.True(BuiltInParts.Catalog.TryGetPart(BuiltInParts.Generic2Pin, out var generic));
        Assert.Equal(Completeness.Partial, generic.Completeness);
    }

    [Fact]
    public void InMemoryCatalog_FindsPartsAndRejectsDuplicates()
    {
        Assert.True(TestParts.Catalog.TryGetPart(TestParts.Lamp.Id, out var lamp));
        Assert.Same(TestParts.Lamp, lamp);
        Assert.False(InMemoryPartCatalog.Empty.TryGetPart(TestParts.Lamp.Id, out _));
        Assert.Equal(5, TestParts.Catalog.Parts.Count());
        Assert.Throws<ArgumentException>(() => new InMemoryPartCatalog([TestParts.Lamp, TestParts.Lamp]));
    }

    [Fact]
    public void IoChannel_SupportsMainAndAlternativeKinds()
    {
        var channel = PartPins.FindPinDef(TestParts.Ecu, new("X1", "2"))!.Io!;

        Assert.True(channel.Supports(IoKind.LowSideOut));
        Assert.True(channel.Supports(IoKind.DigitalIn));
        Assert.False(channel.Supports(IoKind.HighSideOut));
    }

    public static TheoryData<string, Part, Completeness> CompletenessCases => new()
    {
        { "device without ports", Device() with { ConnectionPoints = [] }, Completeness.Stub },
        { "port without pins", Device() with { ConnectionPoints = [new PortDef { Id = "X1" }] }, Completeness.Stub },
        { "connector without mating part", TestParts.Ecu with { ConnectionPoints = [TestParts.Ecu.ConnectionPoints[0] with { MatingPartIds = [] }] }, Completeness.Partial },
        { "complete device", TestParts.Lamp, Completeness.Complete },
        { "verified device", TestParts.Lamp with { Completeness = Completeness.Verified }, Completeness.Verified },
        { "housing without cavities", TestParts.Housing2 with { Housing = null }, Completeness.Stub },
        { "housing cavity without terminals", TestParts.Housing2 with { Housing = new ConnectorHousingData { Cavities = [new CavityDef { Id = "1" }] } }, Completeness.Partial },
        { "complete housing", TestParts.Housing2, Completeness.Complete },
        { "terminal without data", Typed(ProductGroupId.Terminal), Completeness.Stub },
        { "terminal", Typed(ProductGroupId.Terminal) with { Terminal = new TerminalData { CsaMinMm2 = 0.35, CsaMaxMm2 = 0.75 } }, Completeness.Complete },
        { "seal", Typed(ProductGroupId.Seal) with { Seal = new SealData(1.2, 1.6) }, Completeness.Complete },
        { "seal with bad range", Typed(ProductGroupId.Seal) with { Seal = new SealData(1.6, 1.2) }, Completeness.Stub },
        { "wire type", Typed(ProductGroupId.WireType) with { WireType = new WireTypeData { CsaMm2 = 0.5, OuterDiaMm = 1.6 } }, Completeness.Complete },
        { "cable without cores", Typed(ProductGroupId.Cable) with { Cable = new CableData() }, Completeness.Stub },
        { "cable", TestParts.CanCable, Completeness.Complete },
        { "splice without points", Typed(ProductGroupId.Splice), Completeness.Stub },
    };

    [Theory]
    [MemberData(nameof(CompletenessCases))]
    public void PartValidator_ComputesCompleteness(string name, Part part, Completeness expected)
    {
        var report = PartValidator.Validate(part);

        Assert.True(expected == report.Completeness, $"{name}: expected {expected}, got {report.Completeness}");
        Assert.Equal(report.Completeness is Completeness.Complete or Completeness.Verified, report.Missing.Count == 0);
    }

    public static TheoryData<string, Part, string> StructureCases => new()
    {
        { "empty mpn", TestParts.Lamp with { Mpn = " " }, "PART_MPN_EMPTY" },
        { "empty id", TestParts.Lamp with { Id = default }, "PART_ID_EMPTY" },
        { "empty category", TestParts.Lamp with { Group = default }, "PART_GROUP_EMPTY" },
        { "duplicate port", TestParts.Lamp with { ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0], TestParts.Lamp.ConnectionPoints[0]] }, "PART_PORT_DUPLICATE" },
        { "empty port id", TestParts.Lamp with { ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { Id = "" }] }, "PART_PORT_ID_EMPTY" },
        { "pins on dynamic port", TestParts.Lamp with { ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { IsDynamic = true }] }, "PART_PIN_ON_DYNAMIC_PORT" },
        { "duplicate pin", TestParts.Lamp with { ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { Pins = [new PinDef { Id = "1" }, new PinDef { Id = "1" }] }] }, "PART_PIN_DUPLICATE" },
        { "empty pin id", TestParts.Lamp with { ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { Pins = [new PinDef { Id = "" }] }] }, "PART_PIN_ID_EMPTY" },
        { "io alt duplicates main", TestParts.Lamp with { ConnectionPoints = [TestParts.Lamp.ConnectionPoints[0] with { Pins = [new PinDef { Id = "1", Io = new IoChannel { Kind = IoKind.DigitalIn, AltKinds = [IoKind.DigitalIn] } }] }] }, "PART_IO_ALT_KIND_DUPLICATE" },
        { "link to unknown pin", TestParts.Relay with { InternalLinks = [new InternalLink(new("P", "30"), new("P", "99"), InternalLinkKind.Short)] }, "PART_LINK_PIN_MISSING" },
        { "self link", TestParts.Relay with { InternalLinks = [new InternalLink(new("P", "30"), new("P", "30"), InternalLinkKind.Short)] }, "PART_LINK_SELF" },
        { "duplicate role", TestParts.Relay with { Functions = [TestParts.Relay.Functions[0], TestParts.Relay.Functions[0]] }, "PART_FUNCTION_DUPLICATE" },
        { "map names an unknown pin", TestParts.Relay with { Functions = [TestParts.Map("coil", TestParts.RelayCoil, "85", "99")] }, "PART_FUNCTION_PIN_MISSING" },
        { "a pin in two functions", TestParts.Relay with { Functions = [TestParts.Map("coil", TestParts.RelayCoil, "85", "86"), TestParts.Map("other", TestParts.RelayCoil, "85", "86") with { Id = "other" }] }, "PART_FUNCTION_PIN_SHARED" },
    };

    [Theory]
    [MemberData(nameof(StructureCases))]
    public void PartValidator_ReportsStructuralErrors(string name, Part part, string code)
    {
        var report = PartValidator.Validate(part);

        Assert.False(report.IsValid, name);
        Assert.Contains(report.Errors, e => e.Code == code);
    }

    private static Part Device() => TestParts.Lamp;

    private static Part Typed(ProductGroupId category) =>
        new() { Id = PartId.Parse("x/y"), Manufacturer = "X", Mpn = "y", Group = category };
}
