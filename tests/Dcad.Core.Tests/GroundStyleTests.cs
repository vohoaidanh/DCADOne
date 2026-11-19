// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;

namespace Dcad.Core.Tests;

/// <summary>DP-12: a ground point is drawn with the library symbol of its style - the project's, or the symbol's own.</summary>
public sealed class GroundStyleTests
{
    private static readonly LibrarySymbol Chassis = Ground(GroundStyle.Chassis, 2.5);

    private static readonly LibrarySymbol Earth = Ground(GroundStyle.Earth, 4);

    private static InMemoryPartCatalog Catalog => new(BuiltInParts.All, [Chassis, Earth]);

    [Fact]
    public void AGroundSymbol_IsDrawnWithTheProjectsStyle_ItsPinAtTheSymbolsPin()
    {
        var (document, symbol) = Setup();

        var drawing = Draw(document, symbol);

        Assert.NotNull(drawing);
        Assert.Equal(Chassis.Graphics, drawing.Graphics);
        Assert.Equal(new SymbolPinAnchor(new LocalPinRef("P", "2"), Point2.Origin, Direction.Up), Assert.Single(drawing.PinAnchors));

        var earth = document with { Settings = document.Settings with { Drawing = document.Settings.Drawing with { GroundSymbol = GroundStyle.Earth } } };
        Assert.Equal(Earth.Graphics, Draw(earth, symbol)!.Graphics);
    }

    [Fact]
    public void ASymbolsOwnStyle_WinsOverTheProjects()
    {
        var (document, symbol) = Setup();
        var own = symbol with { Ext = symbol.Ext.SetItem(GroundStyle.Key, "\"earth\"") };

        Assert.Equal(GroundStyle.Earth, GroundStyle.Own(own));
        Assert.Equal(Earth.Graphics, Draw(document, own)!.Graphics);
    }

    [Fact]
    public void TheGenerator_DrawsAGroundShowingSeveralPins_OrWhoseLibrarySymbolIsMissing()
    {
        var (document, symbol) = Setup();

        Assert.Null(Draw(document, symbol with { PinSubset = [] })); // the device has two pins: the long bar of the generator
        Assert.Null(Draw(document, symbol with { Ext = symbol.Ext.SetItem(GroundStyle.Key, "\"signal\"") })); // not in the catalog
    }

    [Fact]
    public void TheValidator_RejectsAnUnknownGroundSymbol()
    {
        var document = Fixture.Empty();
        document = document with { Settings = document.Settings with { Drawing = new DrawingSettings { GroundSymbol = "copper" } } };

        Assert.Contains(DocumentValidator.Validate(document, Catalog), e => e.Code == "SETTINGS_GROUND_SYMBOL_INVALID");
    }

    private static SymbolDef? Draw(ProjectDocument document, SymbolInstance symbol)
    {
        Assert.True(PartResolver.TryResolve(document, Catalog, BuiltInParts.GroundPoint, out var part));
        return SymbolResolver.ForInstance(document, Catalog, part, symbol);
    }

    private static (ProjectDocument Document, SymbolInstance Symbol) Setup()
    {
        var device = Fixture.NewDevice(1, "GP1", BuiltInParts.GroundPoint, dynamicPins: 2);
        var document = Fixture.Empty() with { Devices = Fixture.Empty().Devices.Add(device.Id, device) };
        return (document, new SymbolInstance { Id = Fixture.Sym(1), DeviceId = device.Id, PinSubset = [new LocalPinRef("P", "2")] });
    }

    private static LibrarySymbol Ground(string style, double bar) => new()
    {
        Id = GroundStyle.SymbolOf(style),
        Graphics = [new LinePrimitive(new Point2(-bar, -2.5), new Point2(bar, -2.5))],
        Pins = [new("1", Point2.Origin, Direction.Up)],
    };
}
