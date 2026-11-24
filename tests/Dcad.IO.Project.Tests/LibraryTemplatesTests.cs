// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>SF-08: the bundled template parts claim every symbol of the palette and are valid, with and without a value.</summary>
public sealed class LibraryTemplatesTests
{
    private static readonly LibraryStore Library = LibraryStore.Load([Repo.Library]);

    private static readonly InMemoryPartCatalog Catalog = new(Library.Parts, Library.Symbols);

    private static readonly ProjectDocument Empty = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);

    private static IEnumerable<Part> Templates => Library.Parts.Where(p => p.Template is not null);

    public static TheoryData<string> PaletteSymbols => new(Library.Symbols.Where(s => s.Palette).Select(s => s.Id.Value));

    public static TheoryData<string> PlotFrameIds => new(Library.Parts.Where(p => p.Template is not null).Select(p => p.Id.Value));

    [Theory]
    [MemberData(nameof(PaletteSymbols))]
    public void EverySymbolOfThePalette_HasADefaultTemplate(string id)
    {
        var symbol = SymbolRef.Parse(id);

        var template = PartTemplates.DefaultFor(symbol, Empty, Catalog);

        Assert.NotNull(template);
        Assert.Contains(template.SymbolMaps, m => m.Symbol == symbol);
    }

    [Fact]
    public void NoTwoTemplates_ClaimOneSymbol()
    {
        var claims = Templates.SelectMany(t => t.DefaultFor.Select(s => (Symbol: s, Part: t.Id)));

        Assert.All(claims.GroupBy(c => c.Symbol), g => Assert.True(g.Count() == 1, $"{g.Key} is claimed by {string.Join(", ", g.Select(c => c.Part))}"));
    }

    [Theory]
    [MemberData(nameof(PlotFrameIds))]
    public void ATemplate_IsValid_AndItsMapsFitItsSymbols(string id)
    {
        Assert.True(Library.TryGetPart(PartId.Parse(id), out var part));

        Assert.Empty(PartValidator.Validate(part).Errors);
        Assert.Empty(SymbolValidator.CheckMaps(part, s => Library.TryGetSymbol(s, out var symbol) ? symbol : null));
        Assert.Equal(PartValidator.Validate(part).Completeness, part.Completeness);
    }

    [Theory]
    [MemberData(nameof(PlotFrameIds))]
    public void EveryPreset_MakesAValidDerivedPart(string id)
    {
        Assert.True(Library.TryGetPart(PartId.Parse(id), out var template));
        if (template.Template!.ValueAttribute is null)
        {
            return;
        }

        Assert.NotEmpty(template.Template.Presets);
        foreach (var preset in template.Template.Presets)
        {
            Assert.True(PartTemplates.TryNormalizeValue(template, preset, out var value, out _));
            var derived = PartTemplates.Derive(template, value);
            Assert.Empty(PartValidator.Validate(derived).Errors);
            Assert.NotEqual(string.Empty, PartTemplates.DisplayValue(derived, template));
            Assert.Equal(PartTemplates.DisplayValue(derived, template), PartTemplates.DisplayValue(derived));
        }
    }

    [Fact]
    public void AFuse_At20_IsRatedOnBothPins_AndHasAFuseLink()
    {
        Assert.True(Library.TryGetPart(PartId.Parse("generic/fuse-blade"), out var template));

        var fuse = PartTemplates.Derive(template, "20");

        Assert.Equal(PartId.Parse("generic/fuse-blade_20"), fuse.Id);
        Assert.Equal("20", fuse.Attributes["rating"]);
        Assert.All(fuse.Ports.Single().Pins, p => Assert.Equal(20, p.MaxCurrentA));
        Assert.Contains(fuse.InternalLinks, l => l.Kind == InternalLinkKind.Fuse);
        Assert.Equal(PartCategory.Fuse, fuse.Category);
    }

    [Theory]
    [InlineData("dcad.iec/resistor", "R")]
    [InlineData("dcad.iec/capacitor", "C")]
    [InlineData("dcad.iec/diode", "V")]
    [InlineData("dcad.iec/mosfet-n", "Q")]
    [InlineData("dcad.iec/termination-resistor", "R")]
    public void TheElectronicTemplates_ChooseTheirTagPrefix(string symbol, string prefix) =>
        Assert.Equal(prefix, PartTemplates.DefaultFor(SymbolRef.Parse(symbol), Empty, Catalog)!.TagPrefix);

    [Theory]
    [InlineData("dcad.iec/fuse")]
    [InlineData("dcad.iec/lamp")]
    [InlineData("dcad.iec/relay-coil")]
    public void TheOthers_FollowTheirCategorysPrefix(string symbol) =>
        Assert.Null(PartTemplates.DefaultFor(SymbolRef.Parse(symbol), Empty, Catalog)!.TagPrefix);

    [Fact]
    public void TheRelaySymbols_AreClaimedByTheirParts()
    {
        Assert.Equal("generic/micro-relay-5pin", PartTemplates.DefaultFor(SymbolRef.Parse("dcad.iec/relay-coil"), Empty, Catalog)!.Id.Value);
        Assert.Equal("generic/micro-relay-5pin", PartTemplates.DefaultFor(SymbolRef.Parse("dcad.iec/contact-changeover"), Empty, Catalog)!.Id.Value);
        Assert.Equal("generic/relay-spst-no", PartTemplates.DefaultFor(SymbolRef.Parse("dcad.iec/contact-no"), Empty, Catalog)!.Id.Value);
        Assert.Equal("generic/relay-spst-nc", PartTemplates.DefaultFor(SymbolRef.Parse("dcad.iec/contact-nc"), Empty, Catalog)!.Id.Value);
    }

    [Fact]
    public void TheSymbolsPlacedByACommand_HaveNoTemplate()
    {
        foreach (var symbol in Library.Symbols.Where(s => !s.Palette))
        {
            Assert.Null(PartTemplates.DefaultFor(symbol.Id, Empty, Catalog));
        }
    }

    [Theory]
    [InlineData("generic/relay-2co", "coil contact-1 contact-2", "contactNO contactNC contactNO contactNC")]
    [InlineData("generic/relay-4co", "coil contact-1 contact-2 contact-3 contact-4", "contactNO contactNC contactNO contactNC contactNO contactNC contactNO contactNC")]
    [InlineData("generic/relay-2no", "coil contact-1 contact-2", "contactNO contactNO")]
    [InlineData("generic/switch-2pole", "pole-1 pole-2", "contactNO contactNO")]
    public void TheMultiPieceTemplates_HaveNumberedRoles_AndTheirContacts(string id, string roles, string contacts)
    {
        // MD-07, D-49: several pieces of one kind are numbered from 1; each contact role has its links.
        Assert.True(Catalog.TryGetPart(PartId.Parse(id), out var part));

        Assert.Equal(roles.Split(' '), part.SymbolMaps.Select(m => m.Role));
        Assert.Equal(contacts.Split(' '), part.InternalLinks.Where(l => l.Kind != InternalLinkKind.Coil).Select(l => l.Kind == InternalLinkKind.ContactNO ? "contactNO" : "contactNC"));
        Assert.Empty(PartValidator.Validate(part).Errors);
        Assert.All(part.SymbolMaps, m => Assert.NotNull(SymbolResolver.Find(Empty, Catalog, part, m.Role)));
    }
}
