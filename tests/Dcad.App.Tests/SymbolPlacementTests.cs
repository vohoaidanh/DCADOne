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

/// <summary>SF-03, SF-04, ADR 0023 §3: what placing a symbol creates - a device with no part and one function of its block,
/// with the value of the block's value field, or a device of the part chosen.</summary>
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
    public void ASymbol_PlacesADeviceWithNoPart_AndOneFunctionOfItsBlock()
    {
        var placement = Create("dcad.iec/fuse");
        var (device, function, made) = placement.NewDevice(Empty, Catalog, new DeviceId(Guid.NewGuid()), "F1");

        Assert.Null(placement.Part);
        Assert.Empty(device.Parts);
        Assert.Equal("fuse", function);
        Assert.Equal("fuse", placement.Role);
        Assert.Equal(FunctionTypeId.Parse("dcad/fuse"), made!.Type);
        Assert.Equal(["1", "2"], made.Points.Keys.Order());
        Assert.True(placement.TakesValue);
        Assert.Equal("A", placement.Unit);
        Assert.Equal("F1", placement.SuggestTag(Catalog, []));
        Assert.NotNull(placement.Drawing(Empty, Catalog, null));
    }

    [Theory]
    [InlineData("20", "20")]
    [InlineData("20 A", "20")]
    [InlineData("7.5a", "7.5")]
    public void AValue_IsTheNewFunctionsValue(string text, string value)
    {
        var placement = Create("dcad.iec/fuse", text);
        var (_, _, made) = placement.NewDevice(Empty, Catalog, new DeviceId(Guid.NewGuid()), "F1");

        Assert.Equal(value, placement.Value);
        Assert.Equal(value, made!.Values["rating"]);
        Assert.Equal($"{value} A", placement.DisplayValue);
    }

    [Fact]
    public void AnInvalidValue_IsRefusedWithTheText()
    {
        Assert.False(SymbolPlacement.TryCreate(Empty, Catalog, SymbolRef.Parse("dcad.iec/fuse"), "abc", out var placement, out var error));
        Assert.Null(placement);
        Assert.Contains("'abc'", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ASymbolWhoseBlockHasNoValueField_RefusesOne()
    {
        Assert.False(Create("dcad.iec/diode").TakesValue);
        Assert.False(SymbolPlacement.TryCreate(Empty, Catalog, SymbolRef.Parse("dcad.iec/diode"), "12", out _, out var error));
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void ASymbolOfNoBlock_PlacesABlackBoxFunction()
    {
        var valve = new LibrarySymbol
        {
            Id = SymbolRef.Parse("acme.sym/valve"),
            Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Valve")]),
            Pins = [new("1", new Point2(0, 0), Direction.Left), new("2", new Point2(5, 0), Direction.Right)],
        };
        var document = Empty with { LocalSymbols = ValueDictionary.Create([new KeyValuePair<SymbolRef, LibrarySymbol>(valve.Id, valve)]) };

        var placement = Create("acme.sym/valve", null, document);

        Assert.Equal(FunctionTypes.BlackBox, placement.NewDevice(document, Catalog, new DeviceId(Guid.NewGuid()), "A1").NewFunction!.Type);
        Assert.False(placement.TakesValue);
    }

    [Fact]
    public void ARealPart_PlacesItsFunctions_TheSymbolsFirst_AndTakesNoValue()
    {
        var relay = Catalog.Parts.Single(p => p.Id == PartId.Parse("generic/micro-relay-5pin"));
        var coil = SymbolPlacement.ForPart(Empty, Catalog, SymbolRef.Parse("dcad.iec/relay-coil"), relay)!;
        var contact = SymbolPlacement.ForPart(Empty, Catalog, SymbolRef.Parse("dcad.iec/contact-changeover"), relay)!;

        Assert.Equal(["coil", "contact"], coil.Roles);
        Assert.Equal(["contact", "coil"], contact.Roles);
        Assert.False(coil.TakesValue);
        var (device, function, made) = coil.NewDevice(Empty, Catalog, new DeviceId(Guid.NewGuid()), "K1");
        Assert.Equal(relay.Id, DeviceParts.MainId(device));
        Assert.Equal("coil", function);
        Assert.Null(made);
    }

    [Fact]
    public void AnUnknownSymbol_IsNotPlaceable() =>
        Assert.False(SymbolPlacement.TryCreate(Empty, Catalog, SymbolRef.Parse("dcad.iec/none"), null, out _, out _));
}
