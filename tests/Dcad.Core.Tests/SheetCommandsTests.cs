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
}
