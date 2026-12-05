// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Parts;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>SF-03, SF-04: what placing a symbol creates - the template, the plain part, the part of a value.</summary>
public sealed class SymbolPlacementTests
{
    private static readonly InMemoryPartCatalog Catalog = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "tests", "TestLibrary"), Path.Combine(FindRepoRoot(), "library"));

    private static readonly ProjectDocument Empty = ProjectDocument.Create("t", DateTimeOffset.UnixEpoch);

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Could not find repository root.");
    }

    private static SymbolPlacement Create(string symbol, string? value = null, ProjectDocument? document = null)
    {
        Assert.True(SymbolPlacement.TryCreate(document ?? Empty, Catalog, SymbolRef.Parse(symbol), value, out var placement, out var error), error);
        Assert.Equal(string.Empty, error);
        return placement!;
    }

    [Fact]
    public void ASymbolWithATemplate_PlacesTheTemplate()
    {
        var placement = Create("dcad.iec/fuse");

        Assert.Equal(PartId.Parse("generic/fuse-blade"), placement.Part.Id);
        Assert.Equal(placement.Template, placement.Part);
        Assert.Equal(string.Empty, placement.Value);
        Assert.True(placement.TakesValue);
        Assert.Equal("A", placement.Unit);
        Assert.Contains("20", placement.Presets);
        Assert.Equal("symbol", placement.Role);
        Assert.Empty(placement.SetupCommands(Empty, Catalog));
    }

    [Theory]
    [InlineData("20", "20")]
    [InlineData("20 A", "20")]
    [InlineData("7.5a", "7.5")]
    public void AValue_MakesTheDerivedPart_ThatIsAddedToTheProject(string text, string value)
    {
        var placement = Create("dcad.iec/fuse", text);

        Assert.Equal(value, placement.Value);
        Assert.Equal(PartId.Parse($"generic/fuse-blade_{value}"), placement.Part.Id);
        Assert.Equal(PartId.Parse("generic/fuse-blade"), placement.Part.DerivedFrom);
        Assert.Equal(placement.Part, Assert.IsType<Dcad.Core.Commands.Parts.AddLocalPart>(Assert.Single(placement.SetupCommands(Empty, Catalog))).Part);
    }

    [Fact]
    public void ThePartAlreadyInTheProject_IsNotAddedAgain()
    {
        var first = Create("dcad.iec/fuse", "20");
        var document = Empty with { LocalParts = ValueDictionary.Create([new KeyValuePair<PartId, Part>(first.Part.Id, first.Part)]) };

        Assert.Empty(Create("dcad.iec/fuse", "20", document).SetupCommands(document, Catalog));
    }

    [Fact]
    public void AnInvalidValue_IsRefusedWithTheText()
    {
        Assert.False(SymbolPlacement.TryCreate(Empty, Catalog, SymbolRef.Parse("dcad.iec/fuse"), "abc", out var placement, out var error));
        Assert.Null(placement);
        Assert.Contains("'abc'", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ASymbolThatTakesNoValue_RefusesOne()
    {
        Assert.False(Create("dcad.iec/motor").TakesValue);
        Assert.False(SymbolPlacement.TryCreate(Empty, Catalog, SymbolRef.Parse("dcad.iec/motor"), "12", out _, out var error));
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void ADerivedIdTakenByAnotherPart_BlocksThePlacement()
    {
        var clash = PartTemplates.Derive(Create("dcad.iec/fuse").Part, "20") with { DerivedFrom = null, Description = "Mine" };
        var document = Empty with { LocalParts = ValueDictionary.Create([new KeyValuePair<PartId, Part>(clash.Id, clash)]) };

        Assert.False(SymbolPlacement.TryCreate(document, Catalog, SymbolRef.Parse("dcad.iec/fuse"), "20", out _, out var error));
        Assert.Contains("generic/fuse-blade_20", error, StringComparison.Ordinal);
        Assert.Contains("generic/fuse-blade", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ASymbolNoTemplateClaims_PlacesItsPlainPart()
    {
        var valve = new LibrarySymbol
        {
            Id = SymbolRef.Parse("acme.sym/valve"),
            Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Valve")]),
            Pins = [new("1", new Point2(0, 0), Direction.Left), new("2", new Point2(5, 0), Direction.Right)],
        };
        var document = Empty with { LocalSymbols = ValueDictionary.Create([new KeyValuePair<SymbolRef, LibrarySymbol>(valve.Id, valve)]) };

        var placement = Create("acme.sym/valve", null, document);

        Assert.Equal(PartId.Parse("local/acme.sym.valve"), placement.Part.Id);
        Assert.False(placement.TakesValue);
        Assert.IsType<Dcad.Core.Commands.Parts.AddLocalPart>(Assert.Single(placement.SetupCommands(document, Catalog)));
    }

    [Fact]
    public void ARelayCoil_PlacesTheRelay_CoilFirst_ThenItsContact()
    {
        var coil = Create("dcad.iec/relay-coil");
        var contact = Create("dcad.iec/contact-changeover");

        Assert.Equal(PartId.Parse("generic/micro-relay-5pin"), coil.Part.Id);
        Assert.Equal(["coil", "contact"], coil.Roles);
        Assert.Equal("coil", coil.Role);
        Assert.Equal(["contact", "coil"], contact.Roles);
        Assert.Equal("contact", contact.Role);
    }

    [Fact]
    public void AnUnknownSymbol_IsNotPlaceable() =>
        Assert.False(SymbolPlacement.TryCreate(Empty, Catalog, SymbolRef.Parse("dcad.iec/none"), null, out _, out _));
}
