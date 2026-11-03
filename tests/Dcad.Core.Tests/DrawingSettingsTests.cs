// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Tests;

/// <summary>CORE-D1: the project's tag format and category default symbols (REP-03).</summary>
public sealed class DrawingSettingsTests
{
    private static readonly SymbolRef CoilRef = SymbolRef.Parse("dcad.iec/coil");
    private static readonly SymbolRef ContactRef = SymbolRef.Parse("dcad.iec/contact");

    private static readonly LibrarySymbol Coil = new()
    {
        Id = CoilRef,
        Pins = [new("A1", new Point2(0, 0), Direction.Up), new("A2", new Point2(0, 5), Direction.Down)],
    };

    private static readonly LibrarySymbol Contact = new()
    {
        Id = ContactRef,
        Pins = [new("11", new Point2(0, 0), Direction.Up), new("14", new Point2(0, 5), Direction.Down), new("12", new Point2(5, 5), Direction.Down)],
    };

    private static readonly Part Plain = TestParts.Relay with { Symbols = [] };

    private static readonly InMemoryPartCatalog Catalog = new([Plain], [Coil, Contact]);

    private static ProjectDocument WithDefaults(params DefaultSymbol[] defaults)
    {
        var document = Fixture.Empty();
        var map = ValueDictionary.Create([new KeyValuePair<PartCategory, ValueList<DefaultSymbol>>(PartCategory.Relay, ValueList.From(defaults))]);
        return document with { Settings = document.Settings with { Drawing = new DrawingSettings { DefaultSymbols = map } } };
    }

    [Theory]
    [InlineData("{tag}", "A", "K1")]
    [InlineData("-{tag}", "A", "-K1")]
    [InlineData("+{location}-{tag}", "A", "+A-K1")]
    [InlineData("+{location}-{tag}", null, "-K1")]
    public void FormatTag_FollowsTheProjectOption(string format, string? location, string expected) =>
        Assert.Equal(expected, new DrawingSettings { TagFormat = format }.FormatTag("K1", location));

    [Fact]
    public void Validator_RejectsAnUnknownTagFormat()
    {
        var document = Fixture.Empty();
        document = document with { Settings = document.Settings with { Drawing = new DrawingSettings { TagFormat = "{oops}" } } };

        Assert.Contains(DocumentValidator.Validate(document, Catalog), e => e.Code == "SETTINGS_TAG_FORMAT_INVALID");
    }

    [Fact]
    public void Defaults_GiveThePartsPinsInOrderRoleAfterRole()
    {
        var document = WithDefaults(new("coil", CoilRef), new("contact", ContactRef));

        Assert.Equal(["coil", "contact"], SymbolResolver.Roles(document, Catalog, Plain));
        var pins = Plain.Ports[0].Pins.Select(p => p.Id).ToList();
        var coil = SymbolResolver.Find(document, Catalog, Plain, "coil")!;
        var contact = SymbolResolver.Find(document, Catalog, Plain, "contact")!;
        Assert.Equal(pins.Take(2), coil.PinAnchors.Select(a => a.Pin.Pin));
        Assert.Equal(pins.Skip(2), contact.PinAnchors.Select(a => a.Pin.Pin));
    }

    [Theory]
    [InlineData("too few")]
    [InlineData("too many")]
    [InlineData("missing")]
    public void Defaults_DoNotApplyWhenThePinsDoNotAddUp(string kind)
    {
        var document = kind switch
        {
            "too few" => WithDefaults(new DefaultSymbol("coil", CoilRef)),
            "too many" => WithDefaults(new("a", ContactRef), new("b", ContactRef)),
            _ => WithDefaults(new("coil", CoilRef), new("lost", SymbolRef.Parse("x/lost"))),
        };

        Assert.Empty(SymbolResolver.Roles(document, Catalog, Plain));
    }

    [Fact]
    public void Defaults_DoNotApplyToAPartWithItsOwnSymbolsOrMaps()
    {
        var document = WithDefaults(new("coil", CoilRef), new("contact", ContactRef));

        Assert.Empty(SymbolResolver.Maps(document, Catalog, Plain with { Symbols = [new SymbolDef { Id = "own" }] }));
        var mapped = Plain with { SymbolMaps = [new SymbolMap { Role = "m", Symbol = CoilRef }] };
        Assert.Equal("m", Assert.Single(SymbolResolver.Maps(document, Catalog, mapped)).Role);
    }

    [Fact]
    public void Validator_RejectsARoleDrawnTwice()
    {
        var document = WithDefaults(new("coil", CoilRef), new("coil", ContactRef));

        Assert.Contains(DocumentValidator.Validate(document, Catalog), e => e.Code == "SETTINGS_DEFAULT_SYMBOL_DUPLICATE");
    }

    [Fact]
    public void AddingABuiltInDevice_EmbedsTheDefaultSymbolItDrawsWith()
    {
        var document = Fixture.Empty();
        var map = ValueDictionary.Create([new KeyValuePair<PartCategory, ValueList<DefaultSymbol>>(PartCategory.Generic, [new DefaultSymbol("body", CoilRef)])]);
        document = document with { Settings = document.Settings with { Drawing = new DrawingSettings { DefaultSymbols = map } } };
        var store = new DocumentStore(document, new CommandContext(Catalog));

        Assert.True(store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "X1", PartId = BuiltInParts.Generic2Pin })).Succeeded);

        Assert.True(store.Current.LocalSymbols.ContainsKey(CoilRef));
        Assert.Empty(store.Current.LocalParts);
    }

    [Fact]
    public void AddingADevice_EmbedsTheDefaultSymbolsItDrawsWith()
    {
        var store = new DocumentStore(WithDefaults(new("coil", CoilRef), new("contact", ContactRef)), new CommandContext(Catalog));

        Assert.True(store.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "K1", PartId = Plain.Id })).Succeeded);

        Assert.True(store.Current.LocalSymbols.ContainsKey(CoilRef));
        Assert.True(store.Current.LocalSymbols.ContainsKey(ContactRef));
    }
}
