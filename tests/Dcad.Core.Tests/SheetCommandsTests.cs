// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

public sealed class SheetCommandsTests
{
    [Fact]
    public void AddSheet_ValidatesNumberAndTemplate()
    {
        var doc = Build().Run(new AddSheet(NewSheet(2, 2)));

        Assert.Equal(2, doc.Sheets.Count);
        doc.Fails(new AddSheet(NewSheet(3, 2)), "SHEET_NUMBER_DUPLICATE");
        doc.Fails(new AddSheet(NewSheet(3, 0)), "SHEET_NUMBER_INVALID");
        doc.Fails(new AddSheet(NewSheet(3, 3) with { TemplateId = "B9" }), "SHEET_TEMPLATE_MISSING");
        doc.Fails(new AddSheet(NewSheet(2, 5)), "SHEET_ALREADY_EXISTS");
    }

    [Fact]
    public void RenameReorderDelete()
    {
        var doc = Build().Run(new AddSheet(NewSheet(2, 2))).Run(new RenameSheet(S(2), "Power"));
        Assert.Equal("Power", doc.Sheets[S(2)].Title);

        doc = doc.Run(new ReorderSheets([S(2), S(1)]));
        Assert.Equal(1, doc.Sheets[S(2)].Number);
        Assert.Equal(2, doc.Sheets[S(1)].Number);
        doc.Fails(new ReorderSheets([S(2)]), "SHEET_ORDER_INVALID");
        doc.Fails(new ReorderSheets([S(2), S(2)]), "SHEET_ORDER_INVALID");
        doc.Fails(new ReorderSheets([S(2), S(9)]), "SHEET_ORDER_INVALID");

        doc = doc.Run(new DeleteSheet(S(1)));
        Assert.True(doc.Wires.ContainsKey(W(1)));
        Assert.Single(doc.Sheets);
        doc.Fails(new DeleteSheet(S(1)), "SHEET_NOT_FOUND");
        doc.Fails(new RenameSheet(S(1), "x"), "SHEET_NOT_FOUND");
    }

    [Fact]
    public void PlaceSymbol_ValidatesDeviceSymbolAndPins()
    {
        var doc = Build();
        SymbolInstance Symbol(int n, int device) => new() { Id = Sym(n), DeviceId = D(device) };

        doc.Run(new PlaceSymbol(S(1), Symbol(10, Relay) with { SymbolId = "coil" }));
        doc.Fails(new PlaceSymbol(S(1), Symbol(10, 99)), "SYMBOL_DEVICE_MISSING");
        doc.Fails(new PlaceSymbol(S(1), Symbol(10, Relay) with { SymbolId = "nope" }), "SYMBOL_DEF_MISSING");
        doc.Fails(new PlaceSymbol(S(1), Symbol(10, Relay) with { SymbolId = "coil", PinSubset = [new("P", "30")] }), "SYMBOL_PIN_MISSING");
        doc.Fails(new PlaceSymbol(S(1), Symbol(10, Lamp1) with { PinSubset = [new("X1", "9")] }), "SYMBOL_PIN_MISSING");
        doc.Fails(new PlaceSymbol(S(1), Symbol(1, Lamp1)), "SYMBOL_ALREADY_EXISTS");
        doc.Fails(new PlaceSymbol(S(9), Symbol(10, Lamp1)), "SHEET_NOT_FOUND");
    }

    [Fact]
    public void MoveAndRotateSymbols()
    {
        var doc = Build().Run(new MoveSymbols(S(1), [Sym(1), Sym(2)], new Point2(10, -5)));
        Assert.Equal(new Point2(60, 45), doc.Sheets[S(1)].Symbols[Sym(1)].Position);

        doc = doc.Run(new RotateSymbols(S(1), [Sym(1)], Rotation.R90)).Run(new RotateSymbols(S(1), [Sym(1)], Rotation.R270));
        Assert.Equal(Rotation.R0, doc.Sheets[S(1)].Symbols[Sym(1)].Rotation);
        doc.Fails(new MoveSymbols(S(1), [Sym(9)], Point2.Origin), "SYMBOL_NOT_FOUND");
        doc.Fails(new RotateSymbols(S(1), [Sym(9)], Rotation.R90), "SYMBOL_NOT_FOUND");
        doc.Fails(new MoveSymbols(S(9), [Sym(1)], Point2.Origin), "SHEET_NOT_FOUND");
    }

    [Fact]
    public void MoveSheetItems_MovesEveryKindByTheDelta()
    {
        var graphic = new WireGraphic
        {
            Id = Gr(9),
            WireId = W(1),
            Start = new PinGraphicAnchor(Sym(1), new LocalPinRef("P", "87")),
            End = new OffSheetAnchor(new Point2(5, 5), Direction.Right),
            Routing = WireRouting.Manual,
            Vertices = [new Point2(1, 2)],
        };
        var start = Build()
            .Run(new AddLabel(S(1), new SignalLabel { Id = Lbl(1), SignalName = "S", Position = new Point2(1, 1) }))
            .Run(new AddText(S(1), new TextNote { Id = Txt(1), Text = "T", Position = new Point2(2, 2) }))
            .Run(new AddWireGraphic(S(1), graphic));
        var before = start.Sheets[S(1)].Symbols[Sym(1)].Position;

        var doc = start.Run(new MoveSheetItems(
            S(1),
            [EntityRef.Of(Sym(1)), EntityRef.Of(Lbl(1)), EntityRef.Of(Txt(1)), EntityRef.Of(Gr(9))],
            new Point2(10, -5)));

        var sheet = doc.Sheets[S(1)];
        Assert.Equal(before + new Point2(10, -5), sheet.Symbols[Sym(1)].Position);
        Assert.Equal(new Point2(11, -4), sheet.Labels[Lbl(1)].Position);
        Assert.Equal(new Point2(12, -3), sheet.Texts[Txt(1)].Position);
        Assert.Equal(new Point2(11, -3), Assert.Single(sheet.WireGraphics[Gr(9)].Vertices));
        Assert.Equal(graphic.Start, sheet.WireGraphics[Gr(9)].Start); // a pin end comes from its symbol
        Assert.Equal(new Point2(15, 0), Assert.IsType<OffSheetAnchor>(sheet.WireGraphics[Gr(9)].End).Position);
    }

    [Fact]
    public void MoveSheetItems_RejectsWhatItCannotMove()
    {
        var doc = Build();

        doc.Fails(new MoveSheetItems(S(9), [EntityRef.Of(Sym(1))], new Point2(1, 1)), "SHEET_NOT_FOUND");
        doc.Fails(new MoveSheetItems(S(1), [EntityRef.Of(Sym(9))], new Point2(1, 1)), "SYMBOL_NOT_FOUND");
        doc.Fails(new MoveSheetItems(S(1), [EntityRef.Of(Lbl(9))], new Point2(1, 1)), "LABEL_NOT_FOUND");
        doc.Fails(new MoveSheetItems(S(1), [EntityRef.Of(Txt(9))], new Point2(1, 1)), "TEXT_NOT_FOUND");
        doc.Fails(new MoveSheetItems(S(1), [EntityRef.Of(Gr(9))], new Point2(1, 1)), "WIREGRAPHIC_NOT_FOUND");
        doc.Fails(new MoveSheetItems(S(1), [EntityRef.Of(W(1))], new Point2(1, 1)), "MOVE_ITEM_UNSUPPORTED");
    }

    [Fact]
    public void MoveSheetItems_ListedTwice_MovesOnce_AndSaysWhatMoved()
    {
        var doc = Build();
        var before = doc.Sheets[S(1)].Symbols[Sym(1)].Position;
        var twice = new MoveSheetItems(S(1), [EntityRef.Of(Sym(1)), EntityRef.Of(Sym(1))], new Point2(1, 0));

        Assert.Equal(before + new Point2(1, 0), doc.Run(twice).Sheets[S(1)].Symbols[Sym(1)].Position);
        Assert.Equal("Move symbol", twice.Description);
        Assert.Equal("Move 2 symbols", new MoveSheetItems(S(1), [EntityRef.Of(Sym(1)), EntityRef.Of(Sym(2))], Point2.Origin).Description);
        Assert.Equal("Move 2 items", new MoveSheetItems(S(1), [EntityRef.Of(Sym(1)), EntityRef.Of(Lbl(1))], Point2.Origin).Description);
        Assert.Equal("Move 2 symbols", new MoveSheetItems(S(1), [EntityRef.Of(Sym(1)), EntityRef.Of(Sym(2)), EntityRef.Of(Gr(1))], Point2.Origin).Description); // the drawing between them follows
    }

    [Fact]
    public void MirrorSymbols_TogglesMirrored_AndTwiceIsANoOp()
    {
        var doc = Build().Run(new MirrorSymbols(S(1), [Sym(1)]));
        Assert.True(doc.Sheets[S(1)].Symbols[Sym(1)].Mirrored);
        Assert.False(doc.Sheets[S(1)].Symbols[Sym(2)].Mirrored);

        doc = doc.Run(new MirrorSymbols(S(1), [Sym(1)]));
        Assert.Equal(Build(), doc);
        doc.Fails(new MirrorSymbols(S(1), [Sym(9)]), "SYMBOL_NOT_FOUND");
    }

    [Fact]
    public void SetSymbolPins_ChangesWhichPinsASymbolShows_AndTheValidatorGuardsIt()
    {
        var doc = Build().Run(new SetSymbolPins(S(1), Sym(2), [new LocalPinRef("X1", "1")]));
        Assert.Equal([new LocalPinRef("X1", "1")], doc.Sheets[S(1)].Symbols[Sym(2)].PinSubset);

        Assert.Equal(Build(), doc.Run(new SetSymbolPins(S(1), Sym(2), [])));
        doc.Fails(new SetSymbolPins(S(1), Sym(2), [new LocalPinRef("X1", "2")]), "GRAPHIC_ANCHOR_PIN_HIDDEN"); // wire 1 is drawn to X1.1
        doc.Fails(new SetSymbolPins(S(1), Sym(2), [new LocalPinRef("X1", "9")]), "SYMBOL_PIN_MISSING");
        doc.Fails(new SetSymbolPins(S(1), Sym(9), []), "SYMBOL_NOT_FOUND");
    }

    [Fact]
    public void RemoveSymbol_RemovesAnchoredDrawingsOnly()
    {
        var doc = Build().Run(new RemoveSymbol(S(1), Sym(2)));

        Assert.Empty(doc.Sheets[S(1)].WireGraphics);
        Assert.True(doc.Wires.ContainsKey(W(1)));
        Assert.True(doc.Devices.ContainsKey(D(Lamp1)));
        doc.Fails(new RemoveSymbol(S(1), Sym(2)), "SYMBOL_NOT_FOUND");
    }

    private static WireGraphic Graphic(int n, GraphicAnchor start, GraphicAnchor end, int wire = 1) =>
        new() { Id = Gr(n), WireId = W(wire), Start = start, End = end };

    private static PinGraphicAnchor At(int symbol, string port, string pin) => new(Sym(symbol), new(port, pin));

    private static OffSheetAnchor Off() => new(new Point2(400, 50), Direction.Right);

    [Fact]
    public void AddWireGraphic_AllowsOffSheetEnd()
    {
        var doc = Build().Run(new AddWireGraphic(S(1), Graphic(2, At(1, "P", "87"), Off()) with { Routing = WireRouting.Manual, Vertices = [new(100, 50)] }));

        Assert.Equal(2, doc.Sheets[S(1)].WireGraphics.Count);
        AssertValid(doc);
    }

    public static TheoryData<string, WireGraphic, string> InvalidGraphics => new()
    {
        { "unknown wire", Graphic(2, At(1, "P", "87"), Off(), wire: 99), "GRAPHIC_WIRE_MISSING" },
        { "both off sheet", Graphic(2, Off(), Off()), "GRAPHIC_BOTH_OFF_SHEET" },
        { "symbol not on sheet", Graphic(2, At(77, "P", "87"), Off()), "GRAPHIC_ANCHOR_SYMBOL_MISSING" },
        { "pin is not a wire end", Graphic(2, At(1, "P", "30"), Off()), "GRAPHIC_ANCHOR_NOT_WIRE_END" },
        { "same end twice", Graphic(2, At(1, "P", "87"), At(1, "P", "87")), "GRAPHIC_SAME_END" },
    };

    [Theory]
    [MemberData(nameof(InvalidGraphics))]
    public void AddWireGraphic_RejectsInvalidAnchors(string name, WireGraphic graphic, string code)
    {
        Assert.NotEmpty(Build().Fails(new AddWireGraphic(S(1), graphic), code));
        Assert.NotNull(name);
    }

    [Fact]
    public void AddWireGraphic_RejectsPinHiddenBySymbol()
    {
        var doc = Build()
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(5), DeviceId = D(Lamp1), PinSubset = [new("X1", "2")] }));

        doc.Fails(new AddWireGraphic(S(1), Graphic(2, At(5, "X1", "1"), Off())), "GRAPHIC_ANCHOR_PIN_HIDDEN");
        doc.Fails(new AddWireGraphic(S(1), Graphic(1, At(5, "X1", "1"), Off())), "GRAPHIC_ALREADY_EXISTS");
    }

    [Fact]
    public void AnAutoDrawing_StoresNoVertices()
    {
        var doc = Build();
        var graphic = doc.Sheets[S(1)].WireGraphics[Gr(1)];

        doc.Fails(new UpdateWireGraphic(S(1), graphic with { Routing = WireRouting.Auto, Vertices = [new(100, 50)] }), "GRAPHIC_AUTO_HAS_VERTICES");
    }

    [Fact]
    public void SetWireRouting_ManualTakesAProfile_AutoDropsIt()
    {
        var doc = Build().Run(new SetWireRouting(S(1), [Gr(1)], WireRouting.Manual, [new Point2(100, 50)]));
        Assert.Equal(WireRouting.Manual, doc.Sheets[S(1)].WireGraphics[Gr(1)].Routing);
        Assert.Equal(new Point2(100, 50), Assert.Single(doc.Sheets[S(1)].WireGraphics[Gr(1)].Vertices));

        var kept = doc.Run(new SetWireRouting(S(1), [Gr(1)], WireRouting.Manual));
        Assert.Single(kept.Sheets[S(1)].WireGraphics[Gr(1)].Vertices);

        doc = doc.Run(new SetWireRouting(S(1), [Gr(1)], WireRouting.Auto));
        Assert.Equal(WireRouting.Auto, doc.Sheets[S(1)].WireGraphics[Gr(1)].Routing);
        Assert.Empty(doc.Sheets[S(1)].WireGraphics[Gr(1)].Vertices);

        doc.Fails(new SetWireRouting(S(9), [Gr(1)], WireRouting.Auto), "SHEET_NOT_FOUND");
        doc.Fails(new SetWireRouting(S(1), [Gr(9)], WireRouting.Auto), "GRAPHIC_NOT_FOUND");
    }

    [Fact]
    public void UpdateAndRemoveWireGraphic()
    {
        var doc = Build();
        var graphic = doc.Sheets[S(1)].WireGraphics[Gr(1)];

        doc = doc.Run(new UpdateWireGraphic(S(1), graphic with { Routing = WireRouting.Manual, Vertices = [new(100, 50)] }));
        Assert.Single(doc.Sheets[S(1)].WireGraphics[Gr(1)].Vertices);
        doc.Fails(new UpdateWireGraphic(S(1), graphic with { Id = Gr(9) }), "GRAPHIC_NOT_FOUND");

        doc = doc.Run(new RemoveWireGraphic(S(1), Gr(1)));
        Assert.Empty(doc.Sheets[S(1)].WireGraphics);
        doc.Fails(new RemoveWireGraphic(S(1), Gr(1)), "GRAPHIC_NOT_FOUND");
    }

    [Fact]
    public void LabelsAndTexts()
    {
        var doc = Build()
            .Run(new AddLabel(S(1), new SignalLabel { Id = Lbl(1), SignalName = "KL30" }))
            .Run(new AddText(S(1), new TextNote { Id = Txt(1), Text = "Note" }));

        doc.Fails(new AddLabel(S(1), new SignalLabel { Id = Lbl(1), SignalName = "X" }), "LABEL_ALREADY_EXISTS");
        doc.Fails(new AddLabel(S(1), new SignalLabel { Id = Lbl(2), SignalName = " " }), "LABEL_NAME_EMPTY");
        doc.Fails(new AddLabel(S(1), new SignalLabel { Id = Lbl(2), SignalName = "X", AttachedWireId = W(99) }), "LABEL_WIRE_MISSING");
        doc.Fails(new AddText(S(1), new TextNote { Id = Txt(1), Text = "x" }), "TEXT_ALREADY_EXISTS");
        doc.Fails(new AddText(S(1), new TextNote { Id = Txt(2), Text = "" }), "TEXT_EMPTY");
        doc.Fails(new AddText(S(1), new TextNote { Id = Txt(2), Text = "x", HeightMm = 0 }), "TEXT_HEIGHT_INVALID");

        doc = doc.Run(new RemoveLabel(S(1), Lbl(1))).Run(new RemoveText(S(1), Txt(1)));
        Assert.Empty(doc.Sheets[S(1)].Labels);
        Assert.Empty(doc.Sheets[S(1)].Texts);
        doc.Fails(new RemoveLabel(S(1), Lbl(1)), "LABEL_NOT_FOUND");
        doc.Fails(new RemoveText(S(1), Txt(1)), "TEXT_NOT_FOUND");
    }

    [Fact]
    public void UpdateText_UpdatesContentAndStyle()
    {
        var doc = Build().Run(new AddText(S(1), new TextNote { Id = Txt(1), Text = "Initial" }));
        var updated = new TextNote
        {
            Id = Txt(1),
            Text = "Updated note",
            Position = new Point2(50, 60),
            HeightMm = 3.5,
            Rotation = Rotation.R90,
            HAlign = HorizontalAlign.Center,
            VAlign = VerticalAlign.Middle,
            Bold = true,
            Italic = true,
            Framed = true,
            Ext = ValueDictionary.Create([new KeyValuePair<string, string>("custom.key", "val")]),
        };

        doc = doc.Run(new UpdateText(S(1), updated));
        var note = doc.Sheets[S(1)].Texts[Txt(1)];
        Assert.Equal("Updated note", note.Text);
        Assert.Equal(new Point2(50, 60), note.Position);
        Assert.Equal(3.5, note.HeightMm);
        Assert.Equal(Rotation.R90, note.Rotation);
        Assert.Equal(HorizontalAlign.Center, note.HAlign);
        Assert.Equal(VerticalAlign.Middle, note.VAlign);
        Assert.True(note.Bold);
        Assert.True(note.Italic);
        Assert.True(note.Framed);
        Assert.Equal("val", note.Ext["custom.key"]);

        doc.Fails(new UpdateText(S(99), updated), "SHEET_NOT_FOUND");
        doc.Fails(new UpdateText(S(1), updated with { Id = Txt(99) }), "TEXT_NOT_FOUND");
    }

    [Fact]
    public void UpdateLabel_UpdatesSignalAndRotation()
    {
        var doc = Build().Run(new AddLabel(S(1), new SignalLabel { Id = Lbl(1), SignalName = "SIG1" }));
        var updated = new SignalLabel
        {
            Id = Lbl(1),
            SignalName = "SIG1_REV",
            Position = new Point2(20, 30),
            Rotation = Rotation.R180,
            HeightMm = 3.0,
            Ext = ValueDictionary.Create([new KeyValuePair<string, string>("custom.k", "v")]),
        };

        doc = doc.Run(new UpdateLabel(S(1), updated));
        var label = doc.Sheets[S(1)].Labels[Lbl(1)];
        Assert.Equal("SIG1_REV", label.SignalName);
        Assert.Equal(new Point2(20, 30), label.Position);
        Assert.Equal(Rotation.R180, label.Rotation);
        Assert.Equal(3.0, label.HeightMm);
        Assert.Equal("v", label.Ext["custom.k"]);

        doc.Fails(new UpdateLabel(S(99), updated), "SHEET_NOT_FOUND");
        doc.Fails(new UpdateLabel(S(1), updated with { Id = Lbl(99) }), "SIGNALLABEL_NOT_FOUND");
    }

    [Fact]
    public void SheetGraphicCommands_AddUpdateRemove()
    {
        var style = new PrimitiveStyle { Stroke = 0xFF0000, StrokeWidthMm = 0.5, Dash = DashStyle.Dash };
        var graphic = new SheetGraphic
        {
            Id = ShGr(1),
            Primitive = new RectanglePrimitive(new Point2(10, 10), new Point2(30, 40)) { Style = style },
        };

        var doc = Build().Run(new AddSheetGraphic(S(1), graphic));
        Assert.Single(doc.Sheets[S(1)].Graphics);
        Assert.Equal(graphic, doc.Sheets[S(1)].Graphics[ShGr(1)]);

        doc.Fails(new AddSheetGraphic(S(1), graphic), "SHEETGRAPHIC_ALREADY_EXISTS");
        doc.Fails(new AddSheetGraphic(S(99), graphic with { Id = ShGr(2) }), "SHEET_NOT_FOUND");

        var updated = graphic with
        {
            Primitive = new CirclePrimitive(new Point2(50, 50), 15),
            AssetHash = "abc123hash",
        };
        doc = doc.Run(new UpdateSheetGraphic(S(1), updated));
        Assert.Equal(updated, doc.Sheets[S(1)].Graphics[ShGr(1)]);
        doc.Fails(new UpdateSheetGraphic(S(1), updated with { Id = ShGr(99) }), "SHEETGRAPHIC_NOT_FOUND");
        doc.Fails(new UpdateSheetGraphic(S(99), updated), "SHEET_NOT_FOUND");

        doc = doc.Run(new RemoveSheetGraphic(S(1), ShGr(1)));
        Assert.Empty(doc.Sheets[S(1)].Graphics);
        doc.Fails(new RemoveSheetGraphic(S(1), ShGr(1)), "SHEETGRAPHIC_NOT_FOUND");
        doc.Fails(new RemoveSheetGraphic(S(99), ShGr(1)), "SHEET_NOT_FOUND");
    }

    [Fact]
    public void MoveSheetItems_TranslatesSheetGraphicPrimitives()
    {
        var doc = Build()
            .Run(new AddSheetGraphic(S(1), new SheetGraphic
            {
                Id = ShGr(1),
                Primitive = new RectanglePrimitive(new Point2(10, 10), new Point2(20, 30)),
            }))
            .Run(new AddSheetGraphic(S(1), new SheetGraphic
            {
                Id = ShGr(2),
                Primitive = new EllipsePrimitive(new Point2(50, 60), 8, 4),
            }))
            .Run(new AddSheetGraphic(S(1), new SheetGraphic
            {
                Id = ShGr(3),
                Primitive = new CirclePrimitive(new Point2(100, 100), 10),
            }));

        var moveCmd = new MoveSheetItems(S(1), [EntityRef.Of(ShGr(1)), EntityRef.Of(ShGr(2)), EntityRef.Of(ShGr(3))], new Point2(5, -10));
        Assert.Equal("Move 3 graphics", moveCmd.Description);

        doc = doc.Run(moveCmd);
        var r = Assert.IsType<RectanglePrimitive>(doc.Sheets[S(1)].Graphics[ShGr(1)].Primitive);
        Assert.Equal(new Point2(15, 0), r.Corner1);
        Assert.Equal(new Point2(25, 20), r.Corner2);

        var e = Assert.IsType<EllipsePrimitive>(doc.Sheets[S(1)].Graphics[ShGr(2)].Primitive);
        Assert.Equal(new Point2(55, 50), e.Center);
        Assert.Equal(8, e.RadiusX);
        Assert.Equal(4, e.RadiusY);

        var c = Assert.IsType<CirclePrimitive>(doc.Sheets[S(1)].Graphics[ShGr(3)].Primitive);
        Assert.Equal(new Point2(105, 90), c.Center);
        Assert.Equal(10, c.Radius);
    }

    [Fact]
    public void UpdateSheet_UpdatesMetadata_AndFailsOnMissing()
    {
        var doc = Build();
        var original = doc.Sheets[S(1)];
        var updated = original with
        {
            Title = "Updated Page Title",
            TemplateId = SheetTemplateDefaults.A4LandscapeId,
            Kind = SheetKind.Graphic,
            TitleBlock = original.TitleBlock.SetItem("Customer", "Acme"),
        };

        doc = doc.Run(new UpdateSheet(updated));
        Assert.Equal("Updated Page Title", doc.Sheets[S(1)].Title);
        Assert.Equal(SheetTemplateDefaults.A4LandscapeId, doc.Sheets[S(1)].TemplateId);
        Assert.Equal(SheetKind.Graphic, doc.Sheets[S(1)].Kind);
        Assert.Equal("Acme", doc.Sheets[S(1)].TitleBlock["Customer"]);

        doc.Fails(new UpdateSheet(original with { Id = S(99) }), "SHEET_NOT_FOUND");
    }

    [Fact]
    public void RenumberSheets_ValidatesAndRenumbersAtomically()
    {
        var doc = Build().Run(new AddSheet(NewSheet(2, 2)));
        Assert.Equal(1, doc.Sheets[S(1)].Number);
        Assert.Equal(2, doc.Sheets[S(2)].Number);

        // Swap numbers 1 and 2
        var swapMap = ValueDictionary.Create(new Dictionary<SheetId, int>
        {
            [S(1)] = 20,
            [S(2)] = 10,
        });
        doc = doc.Run(new RenumberSheets(swapMap));
        Assert.Equal(20, doc.Sheets[S(1)].Number);
        Assert.Equal(10, doc.Sheets[S(2)].Number);

        // Fails if target number < 1
        var invalidNum = ValueDictionary.Create(new Dictionary<SheetId, int> { [S(1)] = 0 });
        doc.Fails(new RenumberSheets(invalidNum), "SHEET_NUMBER_INVALID");

        // Fails if sheet not found
        var notFound = ValueDictionary.Create(new Dictionary<SheetId, int> { [S(99)] = 5 });
        doc.Fails(new RenumberSheets(notFound), "SHEET_NOT_FOUND");

        // Fails if resulting numbers duplicate an existing sheet
        var dupNum = ValueDictionary.Create(new Dictionary<SheetId, int> { [S(1)] = 10 }); // S(2) is already 10!
        doc.Fails(new RenumberSheets(dupNum), "SHEET_NUMBER_DUPLICATE");
    }

    [Fact]
    public void DuplicateSheet_ClonesAllItemsWithNewIdsAndRemapsAnchors()
    {
        var doc = Build();
        var newSheetId = S(2);
        doc = doc.Run(new DuplicateSheet(S(1), newSheetId, 2, "Duplicate of Sheet 1"));

        Assert.Equal(2, doc.Sheets.Count);
        var dup = doc.Sheets[newSheetId];
        Assert.Equal(2, dup.Number);
        Assert.Equal("Duplicate of Sheet 1", dup.Title);
        Assert.Equal(doc.Sheets[S(1)].Symbols.Count, dup.Symbols.Count);
        Assert.Equal(doc.Sheets[S(1)].WireGraphics.Count, dup.WireGraphics.Count);

        // All symbol IDs on the duplicated sheet must be distinct from original
        foreach (var symId in dup.Symbols.Keys)
        {
            Assert.DoesNotContain(symId, doc.Sheets[S(1)].Symbols.Keys);
        }

        // Remapped wire graphic pin anchors must point to the new symbol IDs
        foreach (var wg in dup.WireGraphics.Values)
        {
            if (wg.Start is PinGraphicAnchor pinStart)
            {
                Assert.Contains(pinStart.Symbol, dup.Symbols.Keys);
            }

            if (wg.End is PinGraphicAnchor pinEnd)
            {
                Assert.Contains(pinEnd.Symbol, dup.Symbols.Keys);
            }
        }

        // Fails on missing source
        doc.Fails(new DuplicateSheet(S(99), S(3), 3), "SHEET_NOT_FOUND");
        // Fails on duplicate sheet id
        doc.Fails(new DuplicateSheet(S(1), S(1), 3), "SHEET_ALREADY_EXISTS");
        // Fails on number < 1
        doc.Fails(new DuplicateSheet(S(1), S(3), 0), "SHEET_NUMBER_INVALID");
        // Fails on duplicate number
        doc.Fails(new DuplicateSheet(S(1), S(3), 1), "SHEET_NUMBER_DUPLICATE");
    }

    [Fact]
    public void SheetKind_Validation()
    {
        var doc = Build();
        // Formboard requires harness
        var fbSheet = NewSheet(2, 2) with { Kind = SheetKind.Formboard, HarnessId = null };
        doc.Fails(new AddSheet(fbSheet), "FORMBOARD_HARNESS_REQUIRED");

        // Nonexistent harness fails
        var missingHarnessSheet = NewSheet(3, 3) with { HarnessId = new HarnessId(Guid.NewGuid()) };
        doc.Fails(new AddSheet(missingHarnessSheet), "SHEET_HARNESS_MISSING");
    }
}
