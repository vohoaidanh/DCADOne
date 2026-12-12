// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>ADR 0023 §2 (step P2): function types say what a piece of a device means; product groups say what kind of part it is.</summary>
public sealed class FunctionTypesTests
{
    private static readonly FunctionDefinition Contact = new()
    {
        Id = FunctionTypeId.Parse("test/contact-co"),
        Group = "contact",
        Points = ["11", "12", "14"],
        Links = [new FunctionLink("11", "12", InternalLinkKind.ContactNC), new FunctionLink("11", "14", InternalLinkKind.ContactNO)],
        Properties = ["ratedCurrentNO", "ratedCurrentNC"],
    };

    [Theory]
    [InlineData("dcad/coil", true)]
    [InlineData("acme.x/contact-co", true)]
    [InlineData("coil", false)]
    [InlineData("Dcad/coil", false)]
    [InlineData("dcad/", false)]
    public void AFunctionTypeId_IsNamespaceSlashName(string text, bool valid) =>
        Assert.Equal(valid, FunctionTypeId.TryParse(text, out _));

    [Fact]
    public void AFixedType_HasItsPointsAndLinks_ForAnyCountAsked()
    {
        Assert.False(Contact.IsDynamic);
        Assert.Equal(["11", "12", "14"], Contact.PointNames(3));
        Assert.Equal(2, Contact.LinksFor(["11", "12", "14"]).Count);
        Assert.True(Contact.Accepts(["11", "12", "14"]));
        Assert.False(Contact.Accepts(["11", "12"]));
        Assert.Empty(FunctionTypes.Validate(Contact));
    }

    [Fact]
    public void PointsAreMatchedByName_AndAnOptionalPointMayBeLeftOut()
    {
        var alternator = new FunctionDefinition
        {
            Id = FunctionTypeId.Parse("test/alternator"),
            Points = ["B+", "B-", "D+"],
            Optional = ["B-", "D+"],
        };

        Assert.True(alternator.Accepts(["B+", "D+"]));
        Assert.True(alternator.Accepts(["B+", "B-", "D+"]));
        Assert.False(alternator.Accepts(["B-", "D+"]));
        Assert.False(alternator.Accepts(["B+", "X"]));
        Assert.True(Contact.Accepts(["14", "11", "12"]));
        Assert.True(FunctionTypes.BuiltIn.Single(t => t.Id == FunctionTypes.Splice).Accepts(["1", "2", "3"]));
        Assert.Contains("FUNCTION_OPTIONAL_UNKNOWN", FunctionTypes.Validate(alternator with { Optional = ["Z"] }).Select(e => e.Code));
    }

    [Fact]
    public void ABlocksLinks_NamePoints_AndAFunctionWithoutAnOptionalPoint_KeepsOnlyTheLinksItHas()
    {
        var lampDual = new FunctionDefinition
        {
            Id = FunctionTypeId.Parse("test/lamp-dual"),
            Points = ["1", "2", "C"],
            Optional = ["2"],
            Links = [new FunctionLink("1", "C", InternalLinkKind.Load), new FunctionLink("2", "C", InternalLinkKind.Load)],
        };

        Assert.Equal([("1", "C"), ("2", "C")], lampDual.LinksFor(["1", "2", "C"]).Select(l => (l.A, l.B)));
        Assert.Equal([("1", "C")], lampDual.LinksFor(["1", "C"]).Select(l => (l.A, l.B)));
    }

    [Fact]
    public void ADynamicType_NamesItsPoints1ToN_AndShortsThemAll()
    {
        var splice = FunctionTypes.BuiltIn.Single(t => t.Id == FunctionTypes.Splice);

        Assert.True(splice.IsDynamic);
        Assert.Equal(["1", "2", "3", "4"], splice.PointNames(4));
        Assert.Equal([("1", "2"), ("1", "3"), ("1", "4")], splice.LinksFor(splice.PointNames(4)).Select(l => (l.A, l.B)));
        Assert.All(splice.LinksFor(splice.PointNames(4)), l => Assert.Equal(InternalLinkKind.Short, l.Kind));
        Assert.True(splice.Accepts(["1", "2"]));
        Assert.False(splice.Accepts(["1"]));
    }

    [Fact]
    public void TheBuiltInTypes_AreTheFewCoreNeeds_AndValid()
    {
        Assert.Equal([FunctionTypes.Splice, FunctionTypes.GroundPoint, FunctionTypes.InlineConnector, FunctionTypes.BlackBox], FunctionTypes.BuiltIn.Select(t => t.Id));
        Assert.All(FunctionTypes.BuiltIn, t => Assert.Empty(FunctionTypes.Validate(t)));
        Assert.Empty(FunctionTypes.BuiltIn.Single(t => t.Id == FunctionTypes.BlackBox).LinksFor(["1", "2", "3"]));
    }

    [Fact]
    public void ATypeIsFound_InTheCatalog_ThenAmongTheBuiltIns()
    {
        var catalog = new InMemoryPartCatalog([], functionTypes: [Contact]);
        var document = ProjectDocument.Create("t", Fixture.Now);

        Assert.True(FunctionTypes.TryFind(document, catalog, Contact.Id, out var found));
        Assert.Equal(Contact, found);
        Assert.True(FunctionTypes.TryFind(document, catalog, FunctionTypes.Splice, out _));
        Assert.False(FunctionTypes.TryFind(document, catalog, FunctionTypeId.Parse("test/missing"), out _));
    }

    [Fact]
    public void ABadType_IsReported()
    {
        var bad = Contact with
        {
            Points = ["1", "1"],
            MinPoints = 2,
            Links = [new FunctionLink("11", "99", InternalLinkKind.Short), new FunctionLink("12", "12", InternalLinkKind.Short)],
            Properties = ["coilVoltage", "coilVoltage"],
            Names = Collections.ValueDictionary<string, string>.Empty.SetItem("english", "x"),
        };

        var codes = FunctionTypes.Validate(bad).Select(e => e.Code).ToList();

        Assert.Contains("FUNCTION_POINT_DUPLICATE", codes);
        Assert.Contains("FUNCTION_POINTS_FIXED_AND_DYNAMIC", codes);
        Assert.Equal(2, codes.Count(c => c == "FUNCTION_LINK_POINT_UNKNOWN"));
        Assert.Contains("FUNCTION_PROPERTY_DUPLICATE", codes);
        Assert.Contains("FUNCTION_NAME_LANGUAGE_INVALID", codes);
        Assert.Contains("FUNCTION_POINTS_NONE", FunctionTypes.Validate(Contact with { Points = [] }).Select(e => e.Code));
    }

    [Fact]
    public void AProductGroup_TakesWhatItLacksFromItsParents()
    {
        var electrical = new ProductGroup { Id = ProductGroupId.Parse("electrical"), Kind = PartKind.Device };
        var relay = new ProductGroup { Id = ProductGroupId.Relay, TagPrefix = "K", Properties = ["coilVoltage"] };
        var mini = new ProductGroup { Id = ProductGroupId.Parse("electrical/relays/mini"), Properties = ["contactRating"] };
        var catalog = new InMemoryPartCatalog([], productGroups: [electrical, relay, mini]);

        Assert.Equal(PartKind.Device, ProductGroups.KindOf(catalog, mini.Id));
        Assert.Equal("K", ProductGroups.TagPrefixOf(catalog, mini.Id));
        Assert.Equal(["coilVoltage", "contactRating"], ProductGroups.PropertiesOf(catalog, mini.Id));
        Assert.Equal([electrical.Id, relay.Id, mini.Id], ProductGroups.Path(catalog, mini.Id).Select(g => g.Id));
        Assert.Null(ProductGroups.KindOf(catalog, ProductGroupId.Parse("nothing/here")));
        Assert.Equal("mini", ProductGroups.NameOf(catalog, mini.Id, "en"));
        Assert.Empty(ProductGroups.Validate(catalog));
    }

    [Fact]
    public void AGroupWithNoParentGroup_OrNoKindOnItsPath_IsReported()
    {
        var orphan = new ProductGroup { Id = ProductGroupId.Parse("x/a"), Kind = PartKind.Device };
        var kindless = new ProductGroup { Id = ProductGroupId.Parse("y") };
        var catalog = new InMemoryPartCatalog([], productGroups: [orphan, kindless]);

        var codes = ProductGroups.Validate(catalog).Select(e => e.Code).ToList();

        Assert.Contains("GROUP_PARENT_MISSING", codes);
        Assert.Contains("GROUP_KIND_MISSING", codes);
    }

    [Fact]
    public void APartKind_IsAnOpenValue_WithTheKnownKinds()
    {
        Assert.Equal(["device", "housing", "terminal", "seal", "wire", "cable", "accessory"], PartKind.Known.Select(k => k.Value));
        Assert.True(PartKind.TryParse("panel.enclosure", out _));
        Assert.False(PartKind.TryParse("Device", out _));
    }
}
