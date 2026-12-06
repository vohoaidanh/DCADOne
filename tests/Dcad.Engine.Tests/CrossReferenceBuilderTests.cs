// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>M3-T4: device and off-sheet cross-references (docs/06-harness-engine.md section 3).</summary>
public sealed class CrossReferenceBuilderTests
{
    [Theory]
    [InlineData(26, 150, "1C")] // inside the left margin and label strip, the first column
    [InlineData(60, 150, "1C")] // the paper's own eighths would say column 2; the drawn grid starts at 25 mm
    [InlineData(80, 150, "2C")]
    [InlineData(409, 286, "8A")]
    [InlineData(5, 5, "1F")]
    public void AZone_IsReadOnTheDrawingArea_TheWayThePageDrawsIt(double x, double y, string zone) =>
        Assert.Equal(zone, CrossReferenceBuilder.ComputeZone(PlotFrameDefaults.Shipped[PlotFrameDefaults.A3LandscapeId], new Point2(x, y)));

    [Fact]
    public void Build_DeviceWithMultipleInstances_ListsOtherLocations()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "GP1", BuiltInParts.GroundPoint, 2)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new(10, 280) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(1), Position = new(400, 10) }));

        var crossRefs = CrossReferenceBuilder.Build(doc, Context.Parts);

        var ref1 = Assert.Single(crossRefs.DeviceReferences, r => r.SymbolInstance == Sym(1));
        var ref2 = Assert.Single(crossRefs.DeviceReferences, r => r.SymbolInstance == Sym(2));
        Assert.Equal(new SheetZone(1, "1A"), ref1.Location);
        Assert.Equal(new SheetZone(2, "8F"), ref2.Location);
        Assert.Equal([new SheetZone(2, "8F")], ref1.Others);
        Assert.Equal([new SheetZone(1, "1A")], ref2.Others);
    }

    [Fact]
    public void Build_RelayDevice_CoilAndContactCrossReferenceEachOther()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "coil", Position = new(10, 280) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(1), Function = "contact", Position = new(400, 10) }));

        var crossRefs = CrossReferenceBuilder.Build(doc, Context.Parts);

        var coilRef = Assert.Single(crossRefs.DeviceReferences, r => r.SymbolInstance == Sym(1));
        var contactRef = Assert.Single(crossRefs.DeviceReferences, r => r.SymbolInstance == Sym(2));
        Assert.Equal([new SheetZone(1, "8F")], coilRef.Others);
        Assert.Equal([new SheetZone(1, "1A")], contactRef.Others);
    }

    [Fact]
    public void ACoilPlacedAlone_ListsItsSpareContact_UnlessTheProjectHidesSpares()
    {
        // MD-04, D-52: the contact image lists every contact of the part; a spare one has no location.
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "coil", Position = new(10, 280) }));

        var coil = Assert.Single(CrossReferenceBuilder.Build(doc, Context.Parts).DeviceReferences);
        var line = Assert.Single(coil.Contacts);
        Assert.True(line.IsSpare);
        Assert.Equal(Dcad.Engine.Devices.FunctionKind.Changeover, line.Kind);
        Assert.Equal("30-87-87a —", line.ToString());

        var hidden = doc with { Settings = doc.Settings with { Drawing = doc.Settings.Drawing with { ShowSpareContacts = false } } };
        Assert.Empty(CrossReferenceBuilder.Build(hidden, Context.Parts).DeviceReferences);
    }

    [Fact]
    public void ACoilAndItsContactAsRoles_ListTheContactWhereItIsDrawn()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "coil", Position = new(10, 280) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(1), Function = "contact", Position = new(400, 10) }));

        var refs = CrossReferenceBuilder.Build(doc, Context.Parts).DeviceReferences;

        Assert.Equal("30-87-87a → 2.8F", Assert.Single(refs.Single(r => r.SymbolInstance == Sym(1)).Contacts).ToString());
        Assert.Equal([new SheetZone(1, "1A")], refs.Single(r => r.SymbolInstance == Sym(2)).Others);
    }

    [Fact]
    public void Build_RelayCoil_ListsItsContactsByPins_ContactsListNone()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), PinSubset = [new("P", "85"), new("P", "86")], Position = new(10, 280) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(1), PinSubset = [new("P", "30"), new("P", "87")], Position = new(400, 10) }));

        var crossRefs = CrossReferenceBuilder.Build(doc, Context.Parts);

        var coil = Assert.Single(crossRefs.DeviceReferences, r => r.SymbolInstance == Sym(1));
        var contact = Assert.Single(crossRefs.DeviceReferences, r => r.SymbolInstance == Sym(2));
        Assert.Equal("30-87 → 2.8F", Assert.Single(coil.Contacts).ToString());
        Assert.Empty(contact.Contacts);
    }

    [Fact]
    public void Build_RelayCoil_ListsASymbolShowingOnlyPartOfAContact()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "K1", TestParts.Relay.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), PinSubset = [new("P", "85"), new("P", "86")], Position = new(10, 280) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(1), PinSubset = [new("P", "30"), new("P", "87")], Position = new(400, 10) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(3), DeviceId = D(1), PinSubset = [new("P", "87a")], Position = new(10, 10) }));

        var crossRefs = CrossReferenceBuilder.Build(doc, Context.Parts);

        var coil = Assert.Single(crossRefs.DeviceReferences, r => r.SymbolInstance == Sym(1));
        Assert.Equal(["30-87 → 1.8F", "87a → 1.1F"], coil.Contacts.Select(l => l.ToString()));
    }

    [Fact]
    public void Build_OffSheetBreaks_PairAcrossSheets()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new(10, 10) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new(10, 10) }))
            .Run(new AddWireGraphic(S(1), new WireGraphic { Id = Gr(1), WireId = W(1), Start = new PinGraphicAnchor(Sym(1), new("X1", "1")), End = new OffSheetAnchor(new(400, 10), Direction.Right) }))
            .Run(new AddWireGraphic(S(2), new WireGraphic { Id = Gr(2), WireId = W(1), Start = new OffSheetAnchor(new(10, 280), Direction.Left), End = new PinGraphicAnchor(Sym(2), new("X1", "1")) }));

        var crossRefs = CrossReferenceBuilder.Build(doc, Context.Parts);

        var fromSheet1 = Assert.Single(crossRefs.OffSheetReferences, r => r.Sheet == S(1));
        var fromSheet2 = Assert.Single(crossRefs.OffSheetReferences, r => r.Sheet == S(2));
        Assert.Equal(new SheetZone(2, "1A"), fromSheet1.Target);
        Assert.Equal(new SheetZone(1, "8F"), fromSheet2.Target);
    }

    [Fact]
    public void Build_LoneOffSheetBreak_HasNullTarget()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new(10, 10) }))
            .Run(new AddWireGraphic(S(1), new WireGraphic { Id = Gr(1), WireId = W(1), Start = new PinGraphicAnchor(Sym(1), new("X1", "1")), End = new OffSheetAnchor(new(400, 10), Direction.Right) }));

        var crossRefs = CrossReferenceBuilder.Build(doc, Context.Parts);

        Assert.Null(Assert.Single(crossRefs.OffSheetReferences).Target);
    }

    [Fact]
    public void Build_LoneOffSheetBreak_TargetsTheFarPinsSymbolOnAnotherSheet()
    {
        // Wire drawn only on sheet 1, ending off-sheet; its other end E2.X1.1 is drawn (as a symbol pin) on sheet 2.
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new(10, 10) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new(10, 10) }))
            .Run(new AddWireGraphic(S(1), new WireGraphic { Id = Gr(1), WireId = W(1), Start = new PinGraphicAnchor(Sym(1), new("X1", "1")), End = new OffSheetAnchor(new(400, 10), Direction.Right) }));

        var crossRefs = CrossReferenceBuilder.Build(doc, Context.Parts);

        Assert.Equal(new SheetZone(2, "1F"), Assert.Single(crossRefs.OffSheetReferences).Target);
    }

    [Fact]
    public void Build_LoneOffSheetBreak_IgnoresAFarPinSymbolOnTheSameSheet_AndOneNotShowingThePin()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new(10, 10) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new(50, 10) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(3), DeviceId = D(2), Position = new(10, 10), PinSubset = [new("X1", "2")] }))
            .Run(new AddWireGraphic(S(1), new WireGraphic { Id = Gr(1), WireId = W(1), Start = new PinGraphicAnchor(Sym(1), new("X1", "1")), End = new OffSheetAnchor(new(400, 10), Direction.Right) }));

        var crossRefs = CrossReferenceBuilder.Build(doc, Context.Parts);

        Assert.Null(Assert.Single(crossRefs.OffSheetReferences).Target);
    }
}
