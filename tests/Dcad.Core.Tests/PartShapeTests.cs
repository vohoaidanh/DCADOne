// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>P9: a part's pins and functions edited as data (the Parts page has no drawing canvas).</summary>
public sealed class PartShapeTests
{
    private static readonly FunctionDefinition Coil = new() { Id = FunctionTypeId.Parse("dcad/coil"), Points = ["A1", "A2"] };

    private static readonly FunctionDefinition Contact = new() { Id = FunctionTypeId.Parse("dcad/contact-no"), Points = ["13", "14"] };

    private static readonly ProductGroup Relays = new() { Id = ProductGroupId.Relay, Kind = PartKind.Device, Functions = [Coil.Id] };

    private static readonly InMemoryPartCatalog Catalog = new([], functionTypes: [Coil, Contact], productGroups: [Relays]);

    private static readonly FunctionDefinition LampBlock = new() { Id = FunctionTypeId.Parse("dcad/lamp"), Points = ["1", "2"], Properties = ["power"] };

    private static readonly ProductGroup Lamps = new() { Id = ProductGroupId.Lamp, Kind = PartKind.Device, Functions = [LampBlock.Id] };

    private static readonly InMemoryPartCatalog LampCatalog = new([], functionTypes: [LampBlock], productGroups: [Lamps]);

    /// <summary>A one-block part (ADR 0023 §2): pins and a value, no function of its own.</summary>
    private static Part Lamp() => new()
    {
        Id = PartId.Parse("acme/l1"),
        Manufacturer = "Acme",
        Mpn = "L1",
        Group = Lamps.Id,
        ConnectionPoints = [new PortDef { Id = "P", Kind = PortKind.Connector, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
        Properties = Collections.ValueDictionary<string, string>.Empty.SetItem("power", "21"),
    };

    private static Part Relay() => ProductGroups.NewPart(Catalog, Relays.Id, PartId.Parse("acme/r1"), "Acme", "R1");

    [Fact]
    public void Pins_AreRenamedAndAdded_AndAPinAFunctionUsesCannotGo()
    {
        var renamed = PartShape.WithPins(Relay(), Catalog, ["1", "2", "30", "87"]);
        var dropped = PartShape.WithPins(Relay(), Catalog, ["2"]);

        Assert.Equal(["1", "2", "30", "87"], PartShape.Pins(renamed.Part!));
        Assert.Equal("PART_PIN_IN_USE", dropped.Error);
        Assert.Null(dropped.Part);
    }

    [Fact]
    public void AFunctionsPoints_GoToPinsThePartHas_AndTheBlockMustTakeThem()
    {
        var start = PartShape.WithPins(Relay(), Catalog, ["1", "2", "85", "86"]).Part!;

        var mapped = PartShape.WithPoints(start, Catalog, "f1", [("A1", "86"), ("A2", "85")]);
        var unknownPin = PartShape.WithPoints(start, Catalog, "f1", [("A1", "99"), ("A2", "85")]);
        var wrongPoint = PartShape.WithPoints(start, Catalog, "f1", [("X", "86"), ("A2", "85")]);

        Assert.Equal("86", PartFunctions.Of(mapped.Part!, Catalog)[0].Points["A1"].Pin);
        Assert.Equal("PART_PIN_UNKNOWN", unknownPin.Error);
        Assert.Equal("PART_FUNCTION_POINTS_TYPE", wrongPoint.Error);
    }

    [Fact]
    public void AOneBlockPart_KeepsItsFunction_WhenAPinIsAdded_AndCannotLoseAPinItUses()
    {
        var grown = PartShape.WithPins(Lamp(), LampCatalog, ["1", "2", "3"]).Part!;
        var shrunk = PartShape.WithPins(Lamp(), LampCatalog, ["1"]);

        var function = Assert.Single(PartFunctions.Of(grown, LampCatalog));
        Assert.Equal(LampBlock.Id, function.Type);
        Assert.Equal("21", function.Values["power"]);
        Assert.False(grown.Properties.ContainsKey("power")); // stored once, on the function
        Assert.Equal(("PART_PIN_IN_USE", "2"), (shrunk.Error, shrunk.Subject));
    }

    [Fact]
    public void AValueOfAOneBlockPart_StaysOnThePart_WhichStaysPinsAndValues()
    {
        var changed = PartAttributes.WithValue(Lamp(), LampCatalog, "power", "5");

        Assert.Empty(changed.Functions);
        Assert.Equal("5", Assert.Single(PartFunctions.Of(changed, LampCatalog)).Values["power"]);
    }

    [Fact]
    public void AFunctionAddedToAOneBlockPart_TakesTheBlocksValueWithIt_StoredOnce()
    {
        var added = PartShape.WithFunction(Lamp(), LampCatalog, LampBlock.Id);

        Assert.Equal(2, PartFunctions.Of(added, LampCatalog).Count);
        Assert.Equal("21", PartFunctions.Of(added, LampCatalog)[0].Values["power"]);
        Assert.False(added.Properties.ContainsKey("power"));
        Assert.Equal("21 W", PartAttributes.ValueOf(added, [], "power"));
    }

    [Fact]
    public void AFunctionIsAddedWithNewPins_AndRemovedKeepingThem()
    {
        var added = PartShape.WithFunction(Relay(), Catalog, Contact.Id);
        var removed = PartShape.WithoutFunction(added, Catalog, "f1");

        Assert.Equal([Coil.Id, Contact.Id], PartFunctions.Of(added, Catalog).Select(f => f.Type));
        Assert.Equal(["1", "2", "3", "4"], PartShape.Pins(added));
        Assert.Equal([Contact.Id], PartFunctions.Of(removed, Catalog).Select(f => f.Type));
        Assert.Equal(4, PartShape.Pins(removed).Count);
    }
}
