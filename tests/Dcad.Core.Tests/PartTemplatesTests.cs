// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>CORE-F2 / SF-05: template parts, derived parts, plain parts, and the validator rules around them.</summary>
public sealed class PartTemplatesTests
{
    private static readonly SymbolRef FuseSymbol = SymbolRef.Parse("dcad.iec/fuse");

    private static readonly LibrarySymbol Fuse = new()
    {
        Id = FuseSymbol,
        Description = "Fuse, blade",
        Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Fuse")]),
        Pins = [new("1", new Point2(0, 0), Direction.Left), new("2", new Point2(15, 0), Direction.Right)],
    };

    private static Part FuseTemplate => new()
    {
        Id = PartId.Parse("generic/fuse-blade"),
        Manufacturer = "Generic",
        Mpn = "fuse-blade",
        Description = "Blade fuse",
        Group = ProductGroupId.Fuse,
        TagPrefix = "F",
        Properties = ValueDictionary.Create([new KeyValuePair<string, string>("kind", "blade")]),
        ConnectionPoints = [new PortDef { Id = "P", Kind = PortKind.Blade, Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }],
        InternalLinks = [new InternalLink(new LocalPinRef("P", "1"), new LocalPinRef("P", "2"), InternalLinkKind.Fuse)],
        Functions = [IdentityMap("symbol", FuseSymbol, "1", "2")],
        DefaultFor = [FuseSymbol],
        Template = new PartTemplate
        {
            ValueAttribute = "rating",
            Quantity = "current",
            Presets = ["5", "7.5", "10", "20"],
            PinRating = true,
        },
        Completeness = Completeness.Complete,
        Provenance = new Provenance("dcad") { License = "CC-BY-SA-4.0" },
        Revision = 3,
    };

    private static PartFunction IdentityMap(string role, SymbolRef symbol, params string[] pins) =>
        new()
        {
            Id = role,
            Type = FunctionTypes.BlackBox,
            Symbol = symbol,
            Points = ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, LocalPinRef>(p, new LocalPinRef("P", p)))),
        };

    private static Part Resistor => FuseTemplate with
    {
        Id = PartId.Parse("generic/resistor"),
        Mpn = "resistor",
        Description = "Resistor",
        Group = ProductGroupId.Generic,
        TagPrefix = "R",
        Properties = ValueDictionary<string, string>.Empty,
        InternalLinks = [new InternalLink(new LocalPinRef("P", "1"), new LocalPinRef("P", "2"), InternalLinkKind.Load)],
        DefaultFor = [FuseSymbol],
        Template = new PartTemplate { ValueAttribute = "resistance", Quantity = "resistance", Presets = ["120", "4.7k"] },
    };

    [Fact]
    public void Derive_AFuseAt20_FollowsTheTable()
    {
        var derived = PartTemplates.Derive(FuseTemplate, "20");

        Assert.Equal(PartId.Parse("generic/fuse-blade_20"), derived.Id);
        Assert.Equal("Generic", derived.Manufacturer);
        Assert.Equal("fuse-blade_20", derived.Mpn);
        Assert.Equal("Blade fuse 20 A", derived.Description);
        Assert.Equal(ProductGroupId.Fuse, derived.Group);
        Assert.Equal("F", derived.TagPrefix);
        Assert.Equal("20", derived.Properties["rating"]);
        Assert.Equal("blade", derived.Properties["kind"]);
        Assert.All(derived.ConnectionPoints.Single().Pins, p => Assert.Equal(20, p.MaxCurrentA));
        Assert.Equal(FuseTemplate.InternalLinks, derived.InternalLinks);
        Assert.Equal(FuseTemplate.Functions, derived.Functions);
        Assert.Null(derived.Template);
        Assert.Equal(FuseTemplate.Id, derived.DerivedFrom);
        Assert.Equal("template", derived.Provenance!.Source);
        Assert.Equal("CC-BY-SA-4.0", derived.Provenance.License);
        Assert.Equal(3, derived.Revision);
        Assert.Equal(Completeness.Complete, derived.Completeness);
    }

    [Theory]
    [InlineData("4700", "generic/resistor_4.7k", "Resistor 4.7 kΩ")]
    [InlineData("1000000", "generic/resistor_1mega", "Resistor 1 MΩ")]
    [InlineData("0.0000001", "generic/resistor_100n", "Resistor 100 nΩ")]
    [InlineData("2000000000", "generic/resistor_2giga", "Resistor 2 GΩ")]
    [InlineData("10", "generic/resistor_10", "Resistor 10 Ω")]
    public void Derive_BuildsTheIdAndTheDisplayValue(string value, string id, string description)
    {
        var derived = PartTemplates.Derive(Resistor, value);

        Assert.Equal(PartId.Parse(id), derived.Id);
        Assert.Equal(description, derived.Description);
    }

    [Fact]
    public void Derive_WithoutPinRating_LeavesThePinsAlone()
    {
        var template = FuseTemplate with { Template = FuseTemplate.Template! with { PinRating = false } };

        Assert.All(PartTemplates.Derive(template, "20").ConnectionPoints.Single().Pins, p => Assert.Null(p.MaxCurrentA));
    }

    [Fact]
    public void Derive_IsDeterministic() =>
        Assert.Equal(PartTemplates.Derive(FuseTemplate, "20"), PartTemplates.Derive(FuseTemplate, "20"));

    [Fact]
    public void Derive_NeedsATemplateWithAValueAttribute_AndANormalizedValue()
    {
        Assert.Throws<ArgumentException>(() => PartTemplates.Derive(FuseTemplate with { Template = null }, "20"));
        Assert.Throws<ArgumentException>(() => PartTemplates.Derive(FuseTemplate with { Template = new PartTemplate() }, "20"));
        Assert.Throws<ArgumentException>(() => PartTemplates.Derive(FuseTemplate, "20 A"));
    }

    [Theory]
    [InlineData("20", "20")]
    [InlineData("  20 ", "20")]
    [InlineData("20A", "20")]
    [InlineData("20 a", "20")]
    [InlineData("7.5", "7.5")]
    [InlineData("", "")]
    public void TryNormalizeValue_AcceptsANumber_AndStripsTheUnit(string text, string expected)
    {
        Assert.True(PartTemplates.TryNormalizeValue(FuseTemplate, text, out var value, out var error));
        Assert.Equal(expected, value);
        Assert.Equal(string.Empty, error);
    }

    [Theory]
    [InlineData("4.7kΩ", "4700")]
    [InlineData("4,7k", "4700")]
    [InlineData("100 µ", "0.0001")]
    [InlineData("100μ", "0.0001")]
    [InlineData("1M", "1000000")]
    [InlineData("33m", "0.033")]
    public void TryNormalizeValue_StoresTheValueInTheBaseUnitOfItsQuantity(string text, string expected)
    {
        Assert.True(PartTemplates.TryNormalizeValue(Resistor, text, out var value, out _));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("4k7")]
    [InlineData("abc")]
    [InlineData("20 V")]
    [InlineData("1e3")]
    [InlineData("1.")]
    public void TryNormalizeValue_RejectsAnythingElse(string text)
    {
        Assert.False(PartTemplates.TryNormalizeValue(FuseTemplate, text, out var value, out var error));
        Assert.Equal(string.Empty, value);
        Assert.Contains(text.Trim(), error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryNormalizeValue_NeedsAValueAttribute() =>
        Assert.False(PartTemplates.TryNormalizeValue(FuseTemplate with { Template = null }, "20", out _, out _));

    [Fact]
    public void DisplayValue_IsTheNumberWithItsUnit_OrEmpty()
    {
        Assert.Equal("20 A", PartTemplates.DisplayValue(PartTemplates.Derive(FuseTemplate, "20")));
        Assert.Equal("4.7 kΩ", PartTemplates.DisplayValue(PartTemplates.Derive(Resistor, "4700")));
        Assert.Equal(string.Empty, PartTemplates.DisplayValue(FuseTemplate));
        Assert.Equal(string.Empty, PartTemplates.DisplayValue(FuseTemplate with { DerivedFrom = FuseTemplate.Id }));
    }

    [Fact]
    public void ADerivedPart_PassesThePartValidator_AndCanBeAddedToAProject()
    {
        var derived = PartTemplates.Derive(FuseTemplate, "20");
        Assert.Empty(PartValidator.Validate(derived).Errors);

        var catalog = new InMemoryPartCatalog([], [Fuse]);
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(catalog));
        Assert.True(store.Execute(new AddLocalPart(derived)).Succeeded);
        Assert.Contains(derived.Id, store.Current.LocalParts.Keys);
    }

    [Fact]
    public void Plain_BuildsOnePartPerSymbol_ThatPassesTheValidator()
    {
        var symbol = new LibrarySymbol
        {
            Id = SymbolRef.Parse("acme.sym/valve"),
            Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Valve")]),
            Function = FunctionTypeId.Parse("acme/valve"),
            Pins = [new("1", new Point2(0, 0), Direction.Left), new("2", new Point2(5, 0), Direction.Right), new("3", new Point2(5, 5), Direction.Down)],
        };

        var catalog = new InMemoryPartCatalog([], productGroups: [new ProductGroup { Id = ProductGroupId.Actuator, Functions = [FunctionTypeId.Parse("acme/valve")] }]);
        var plain = PartTemplates.Plain(symbol, catalog);

        Assert.Equal(PartId.Parse("local/acme.sym.valve"), plain.Id);
        Assert.Equal("Local", plain.Manufacturer);
        Assert.Equal("valve", plain.Mpn);
        Assert.Equal("Valve", plain.Description);
        Assert.Equal(ProductGroupId.Actuator, plain.Group);
        var port = Assert.Single(plain.ConnectionPoints);
        Assert.Equal("P", port.Id);
        Assert.Equal(PortKind.Connector, port.Kind);
        Assert.Equal(["1", "2", "3"], port.Pins.Select(p => p.Id));
        Assert.Empty(plain.InternalLinks);
        var map = Assert.Single(plain.Functions);
        Assert.Equal("symbol", map.Id);
        Assert.Equal(symbol.Id, map.Symbol);
        Assert.Equal(new LocalPinRef("P", "3"), map.Points["3"]);
        Assert.Equal("symbol", plain.Provenance!.Source);
        Assert.Null(plain.Template);
        Assert.Null(plain.DerivedFrom);
        Assert.Empty(PartValidator.Validate(plain).Errors);
        Assert.Empty(SymbolValidator.CheckFunctions(plain, _ => symbol));
    }

    [Fact]
    public void ATemplate_ADerivedPart_AndAPlainPart_AreGeneric_ACatalogPartIsNot()
    {
        var symbol = new LibrarySymbol { Id = SymbolRef.Parse("acme.sym/valve"), Pins = [new("1", new Point2(0, 0), Direction.Left)] };

        Assert.True(PartTemplates.IsGeneric(FuseTemplate));
        Assert.True(PartTemplates.IsGeneric(PartTemplates.Derive(FuseTemplate, "20")));
        Assert.True(PartTemplates.IsGeneric(PartTemplates.Plain(symbol, InMemoryPartCatalog.Empty)));
        Assert.False(PartTemplates.IsGeneric(FuseTemplate with { Template = null }));
    }

    [Fact]
    public void Plain_OfABlockNoGroupStartsWith_IsGeneric() =>
        Assert.Equal(ProductGroupId.Generic, PartTemplates.Plain(Fuse with { Names = ValueDictionary<string, string>.Empty }, InMemoryPartCatalog.Empty).Group);

    [Fact]
    public void DefaultFor_MayBeARealPart_WhichStaysNotGeneric_AndADerivedPartClaimsNothing()
    {
        // ADR 0020 §3: a company's standard relay can be what the coil symbol places.
        var real = FuseTemplate with { Id = PartId.Parse("acme/fuse-20"), Mpn = "fuse-20", Template = null };
        var catalog = new InMemoryPartCatalog([real], [Fuse]);
        var empty = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);

        Assert.Equal(real.Id, PartTemplates.DefaultFor(FuseSymbol, empty, catalog)!.Id);
        Assert.False(PartTemplates.IsGeneric(real));
        Assert.Empty(PartTemplates.Derive(FuseTemplate, "20").DefaultFor);
        Assert.Empty(PartValidator.Validate(real).Errors);
    }

    [Fact]
    public void DefaultFor_PrefersTheProjectsTemplate_ThenTheCatalog_AndTheLowerIdWins()
    {
        var other = FuseTemplate with { Id = PartId.Parse("acme/zz-fuse"), Mpn = "zz-fuse" };
        var lower = FuseTemplate with { Id = PartId.Parse("acme/aa-fuse"), Mpn = "aa-fuse" };
        var catalog = new InMemoryPartCatalog([other, lower, Resistor with { Template = null }], [Fuse]);
        var empty = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);

        Assert.Equal(lower.Id, PartTemplates.DefaultFor(FuseSymbol, empty, catalog)!.Id);

        var local = FuseTemplate with { Id = PartId.Parse("mine/fuse"), Mpn = "fuse" };
        var document = empty with { LocalParts = ValueDictionary.Create([new KeyValuePair<PartId, Part>(local.Id, local)]) };
        Assert.Equal(local.Id, PartTemplates.DefaultFor(FuseSymbol, document, catalog)!.Id);

        Assert.Null(PartTemplates.DefaultFor(SymbolRef.Parse("dcad.iec/none"), empty, catalog));
    }

    [Theory]
    [InlineData("f", "PART_TAG_PREFIX_INVALID")]
    [InlineData("ABCD", "PART_TAG_PREFIX_INVALID")]
    [InlineData("A1", "PART_TAG_PREFIX_INVALID")]
    [InlineData("", "PART_TAG_PREFIX_INVALID")]
    public void PartValidator_ChecksTheTagPrefix(string prefix, string code) =>
        Assert.Contains(PartValidator.Validate(FuseTemplate with { TagPrefix = prefix }).Errors, e => e.Code == code);

    [Theory]
    [InlineData("F")]
    [InlineData("GP")]
    [InlineData("ABC")]
    public void PartValidator_AcceptsOneToThreeCapitals(string prefix) =>
        Assert.Empty(PartValidator.Validate(FuseTemplate with { TagPrefix = prefix }).Errors);

    [Theory]
    [InlineData("unmapped", "PART_DEFAULT_SYMBOL_UNMAPPED")]
    [InlineData("preset", "PART_TEMPLATE_PRESET_INVALID")]
    [InlineData("unit", "PART_TEMPLATE_UNIT_WITHOUT_ATTRIBUTE")]
    [InlineData("rating", "PART_TEMPLATE_PINRATING_UNIT")]
    [InlineData("both", "PART_DERIVED_IS_TEMPLATE")]
    public void PartValidator_ChecksTheTemplate(string kind, string code)
    {
        var part = kind switch
        {
            "unmapped" => FuseTemplate with { DefaultFor = [SymbolRef.Parse("dcad.iec/lamp")] },
            "preset" => FuseTemplate with { Template = FuseTemplate.Template! with { Presets = ["4k7"] } },
            "unit" => FuseTemplate with { Template = new PartTemplate { Quantity = "current" } },
            "rating" => FuseTemplate with { Template = FuseTemplate.Template! with { Quantity = "voltage" } },
            _ => FuseTemplate with { DerivedFrom = PartId.Parse("generic/other") },
        };

        Assert.Contains(PartValidator.Validate(part).Errors, e => e.Code == code);
    }

    [Fact]
    public void PartValidator_AcceptsTheTemplateAndADerivedPartWithoutErrors()
    {
        Assert.Empty(PartValidator.Validate(FuseTemplate).Errors);
        Assert.Empty(PartValidator.Validate(Resistor).Errors);
    }
}
