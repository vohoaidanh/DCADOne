// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>P9 (ADR 0023 §2, §8): a new part starts from its product group; a value is written where it is read.</summary>
public sealed class PartsByGroupTests
{
    private static readonly FunctionDefinition Coil = new()
    {
        Id = FunctionTypeId.Parse("dcad/coil"),
        Points = ["A1", "A2"],
        Properties = ["coilVoltage"],
        Main = true,
    };

    private static readonly FunctionDefinition Changeover = new()
    {
        Id = FunctionTypeId.Parse("dcad/contact-co"),
        Points = ["11", "12", "14"],
    };

    private static readonly FunctionDefinition Splice = new() { Id = FunctionTypeId.Parse("x/splice"), MinPoints = 2 };

    private static readonly ProductGroup Relays = new()
    {
        Id = ProductGroupId.Parse("electrical/relays"),
        Kind = PartKind.Device,
        Properties = ["coilResistance"],
        Functions = [Coil.Id, Changeover.Id],
    };

    private static readonly ProductGroup MiniRelays = new() { Id = ProductGroupId.Parse("electrical/relays/mini") };

    private static readonly ProductGroup Splices = new() { Id = ProductGroupId.Parse("electrical/splice"), Kind = PartKind.Device, Functions = [Splice.Id] };

    private static readonly InMemoryPartCatalog Catalog = new([], functionTypes: [Coil, Changeover, Splice], productGroups: [Relays, MiniRelays, Splices]);

    [Fact]
    public void ANewPart_StartsWithTheFunctionsItsGroupOrAParentNames_EachPointAPin()
    {
        var part = ProductGroups.NewPart(Catalog, MiniRelays.Id, PartId.Parse("acme/r1"), "Acme", "R1");

        Assert.Equal(MiniRelays.Id, part.Group);
        Assert.Equal([Coil.Id, Changeover.Id], PartFunctions.Of(part, Catalog).Select(f => f.Type));
        Assert.Equal(["1", "2", "3", "4", "5"], PartPins.Enumerate(part).Select(p => p.Pin));
        var coil = PartFunctions.Of(part, Catalog)[0];
        Assert.Equal([("A1", "1"), ("A2", "2")], coil.Points.Select(p => (p.Key, p.Value.Pin)).OrderBy(p => p.Key));
        Assert.Empty(FunctionTypes.CheckPart(part, id => FunctionTypes.Find(Catalog, id)));
    }

    [Fact]
    public void ANewPartOfADynamicBlock_HasItsLeastPoints_AndAGroupWithNoFunctions_HasNone()
    {
        var splice = ProductGroups.NewPart(Catalog, Splices.Id, PartId.Parse("acme/s1"), "Acme", "S1");
        var bare = ProductGroups.NewPart(Catalog, ProductGroupId.Parse("electrical/other"), PartId.Parse("acme/x"), "Acme", "X");

        Assert.Equal(2, PartPins.Enumerate(splice).Count());
        Assert.Empty(PartFunctions.Of(bare, Catalog));
        Assert.Empty(PartPins.Enumerate(bare));
    }

    [Fact]
    public void StartingFunctions_ComeFromTheNearestGroupThatNamesThem()
    {
        Assert.Equal([Coil.Id, Changeover.Id], ProductGroups.StartingFunctionsOf(Catalog, MiniRelays.Id));
        Assert.Empty(ProductGroups.StartingFunctionsOf(Catalog, ProductGroupId.Parse("electrical/other")));
    }

    [Fact]
    public void AValue_IsWrittenOnTheGroup_OrOnTheFirstFunctionWhoseBlockHasTheField_AndEmptyRemovesIt()
    {
        var part = ProductGroups.NewPart(Catalog, MiniRelays.Id, PartId.Parse("acme/r1"), "Acme", "R1");

        var withVoltage = PartAttributes.WithValue(part, Catalog, "coilVoltage", "12");
        var withResistance = PartAttributes.WithValue(withVoltage, Catalog, "coilResistance", "80");
        var free = PartAttributes.WithValue(withResistance, Catalog, "colour", "black");

        Assert.Equal("12", PartAttributes.Stored(withVoltage, "coilVoltage"));
        Assert.Equal("12", PartFunctions.Of(withVoltage, Catalog)[0].Values["coilVoltage"]);
        Assert.Equal("80", PartAttributes.Stored(withResistance, "coilResistance"));
        Assert.Equal("black", PartAttributes.Stored(free, "colour"));
        Assert.Null(PartAttributes.Stored(PartAttributes.WithValue(free, Catalog, "coilVoltage", string.Empty), "coilVoltage"));
        Assert.Null(PartAttributes.Stored(PartAttributes.WithValue(free, Catalog, "colour", string.Empty), "colour"));
    }

    [Fact]
    public void AFieldOfThePartsOwn_IsAddedWithItsValue_AndGoesWithItsTextOnThePage()
    {
        var part = ProductGroups.NewPart(Catalog, MiniRelays.Id, PartId.Parse("acme/r1"), "Acme", "R1");
        var colour = new AttributeDef("colour", AttributeKind.Text);

        var own = PartAttributes.WithOwnField(part, colour, "black") with { ShownTexts = [Model.TextField.Attribute("colour")] };
        var gone = PartAttributes.WithoutField(own, "colour");

        Assert.Equal([colour], PartAttributes.OwnDefinitions(own));
        Assert.Equal("black", PartAttributes.Stored(own, "colour"));
        Assert.Empty(PartAttributes.OwnDefinitions(gone));
        Assert.Null(PartAttributes.Stored(gone, "colour"));
        Assert.Empty(gone.ShownTexts);
    }
}
