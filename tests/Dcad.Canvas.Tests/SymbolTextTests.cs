// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using SkiaSharp;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

/// <summary>SY-12, SY-13, SY-14: the texts that go with a placed symbol.</summary>
public sealed class SymbolTextTests
{
    private static ProjectDocument OneLamp(Rotation rotation = Rotation.R0) => Empty()
        .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id) with { Description = "Front", Location = "ENG" }))
        .Run(new AddSheet(NewSheet(1, 1)))
        .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(50, 50), Rotation = rotation }));

    private static List<SymbolTextRenderItem> Texts(ProjectDocument document, SymbolTextKind kind) =>
        SceneBuilder.Build(document.Sheets[S(1)], document, TestParts.Catalog).Items.OfType<SymbolTextRenderItem>().Where(t => t.Kind == kind).ToList();

    private static ProjectDocument With(ProjectDocument document, string field, SymbolText text) =>
        document.Run(new SetSymbolText(S(1), Sym(1), field, text));

    private static ProjectDocument Showing(ProjectDocument document, string field, bool shown = true) =>
        With(document, field, new SymbolText { Shown = shown });

    private static ProjectDocument WithDrawing(ProjectDocument document, DrawingSettings drawing) =>
        document with { Settings = document.Settings with { Drawing = drawing } };

    [Fact]
    public void EverySymbol_ShowsItsTag_AtTheUpperLeftWithoutAnAnchor()
    {
        var document = OneLamp();
        var scene = SceneBuilder.Build(document.Sheets[S(1)], document, TestParts.Catalog);

        var tag = Assert.Single(scene.Items.OfType<SymbolTextRenderItem>(), t => t.Kind == SymbolTextKind.Tag);
        var body = scene.Items.OfType<SymbolRefRenderItem>().Single().Bounds;
        Assert.Equal("E1", tag.Text);
        Assert.Equal(3, tag.HeightMm);
        Assert.Equal(body.MinX, tag.Position.X);
        Assert.True(tag.Position.Y > body.MaxY);
    }

    [Theory]
    [InlineData(DrawingSettings.TagOnly, "E1")]
    [InlineData(DrawingSettings.DashTag, "-E1")]
    [InlineData(DrawingSettings.LocationTag, "+ENG-E1")]
    public void TheTag_FollowsTheProjectFormat(string format, string expected) =>
        Assert.Equal(expected, Texts(WithDrawing(OneLamp(), new DrawingSettings { TagFormat = format }), SymbolTextKind.Tag).Single().Text);

    [Fact]
    public void ATagPlacedByHand_HasItsCentreThere_AndTheSymbolTakesItAlongWhenItTurnsOrMirrors()
    {
        var symbol = OneLamp().Sheets[S(1)].Symbols[Sym(1)];
        var placed = new SymbolText { At = new Point2(10, 5) };

        foreach (var (rotation, mirrored) in new[] { (Rotation.R0, false), (Rotation.R90, false), (Rotation.R180, false), (Rotation.R270, true) })
        {
            var turned = symbol with { Rotation = rotation, Mirrored = mirrored, Texts = symbol.Texts.SetItem(TextField.Tag, placed) };
            var document = OneLamp();
            var tag = Texts(document with { Sheets = document.Sheets.SetItem(S(1), document.Sheets[S(1)] with { Symbols = document.Sheets[S(1)].Symbols.SetItem(Sym(1), turned) }) }, SymbolTextKind.Tag).Single();

            Assert.Equal(turned.ToPage(new Point2(10, 5)), tag.Bounds.Centre);
            Assert.Equal(Rotation.R0, tag.Rotation); // upright, whichever way the symbol is turned
        }
    }

    [Fact]
    public void ADeviceText_ShowsWhenTheSymbolShowsIt_UnderTheTag_EachOnItsOwnLine()
    {
        Assert.Empty(Texts(OneLamp(), SymbolTextKind.Property));

        var description = Showing(OneLamp(), TextField.Description);
        var line = Texts(description, SymbolTextKind.Property).Single();
        Assert.Equal(("Front", TextField.Description), (line.Text, line.Field));
        Assert.True(line.Position.Y < Texts(description, SymbolTextKind.Tag).Single().Position.Y);

        var both = Showing(description, TextField.Part);
        var lines = Texts(both, SymbolTextKind.Property).ToList();
        Assert.Equal(["Front", TestParts.Lamp.Mpn], lines.Select(l => l.Text)); // in field order, one under the other
        Assert.True(lines[1].Position.Y < lines[0].Position.Y);

        Assert.Empty(Texts(Showing(OneLamp(), "other"), SymbolTextKind.Property)); // a field this build does not know
    }

    [Fact]
    public void EachText_MovesOnItsOwn_AndTurnsToVertical()
    {
        var document = Showing(OneLamp(), TextField.Description);
        var tag = Texts(document, SymbolTextKind.Tag).Single().Position;
        var line = Texts(document, SymbolTextKind.Property).Single().Position;

        var moved = With(document, TextField.Tag, new SymbolText { At = new Point2(30, 0) });
        Assert.Equal(line, Texts(moved, SymbolTextKind.Property).Single().Position); // the description stays
        Assert.NotEqual(tag, Texts(moved, SymbolTextKind.Tag).Single().Position);

        var vertical = With(document, TextField.Description, new SymbolText { Shown = true, Rotation = Rotation.R90 });
        var turned = Texts(vertical, SymbolTextKind.Property).Single();
        Assert.Equal(Rotation.R90, turned.Rotation);
        Assert.True(turned.Bounds.Height > turned.Bounds.Width);
    }

    [Fact]
    public void AnAttribute_ShowsWithItsUnit_WhenThePartOrTheSymbolSaysSo()
    {
        var shownByPart = OneLampWith([TextField.Attribute("coilVoltage")]);
        Assert.Contains(Texts(shownByPart, SymbolTextKind.Property), t => t.Text == "12 V" && t.Field == "attr:coilVoltage");

        var hidden = Showing(shownByPart, TextField.Attribute("coilVoltage"), shown: false);
        Assert.DoesNotContain(Texts(hidden, SymbolTextKind.Property), t => t.Field == "attr:coilVoltage");
    }

    private static ProjectDocument OneLampWith(string[] shownTexts)
    {
        var part = TestParts.Lamp with
        {
            Id = PartId.Parse("test/lamp_55"),
            Mpn = "lamp_55",
            Properties = ValueDictionary.Create([new KeyValuePair<string, string>("power", "55"), new KeyValuePair<string, string>("coilVoltage", "12")]),
            ShownTexts = [.. shownTexts],
        };
        return Empty()
            .Run(new Dcad.Core.Commands.Parts.AddLocalPart(part))
            .Run(new AddDevice(NewDevice(1, "E1", part.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new Point2(50, 50) }));
    }

    private static readonly FunctionDefinition LampBlock = new() { Id = FunctionTypeId.Parse("dcad/lamp"), Points = ["1", "2"], Properties = ["power"] };

    /// <summary>A lamp drawn symbol first (ADR 0023 §3): a device with no part whose function holds 55 W.</summary>
    private static ProjectDocument OnePartlessLamp()
    {
        var function = new DeviceFunction
        {
            Type = LampBlock.Id,
            Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("P", "1")), new("2", new("P", "2"))]),
            Values = ValueDictionary.Create([new KeyValuePair<string, string>("power", "55")]),
        };
        return (Empty() with { LocalFunctionTypes = ValueDictionary.FromValues([LampBlock], t => t.Id) })
            .Run(new AddDevice(new Device { Id = D(1), Tag = "E1" }))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceFunction(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "lamp", Position = new Point2(50, 50) }, function));
    }

    [Fact]
    public void TheValue_OfADeviceWithNoPart_ShowsUnlessTheSymbolHidesIt()
    {
        Assert.Equal("55 W", Texts(OnePartlessLamp(), SymbolTextKind.Property).Single().Text);
        Assert.Empty(Texts(Showing(OnePartlessLamp(), TextField.Value, shown: false), SymbolTextKind.Property));
        Assert.Equal(["55 W"], Texts(Showing(OnePartlessLamp(), TextField.Part), SymbolTextKind.Property).Select(t => t.Text));
    }

    [Fact]
    public void TheValue_OfADeviceWithoutOne_ShowsNothing() =>
        Assert.Empty(Texts(Showing(OneLamp(), TextField.Value), SymbolTextKind.Property));

    [Fact]
    public void TheSecondLine_WithoutAnAnchor_StaysClearOfTheDrawing()
    {
        var document = Showing(OneLamp(), TextField.Description);
        var scene = SceneBuilder.Build(document.Sheets[S(1)], document, TestParts.Catalog);
        var body = scene.Items.OfType<SymbolRefRenderItem>().Single().Bounds;

        var line = Texts(document, SymbolTextKind.Property).Single();
        var tag = Texts(document, SymbolTextKind.Tag).Single();

        Assert.True(line.Bounds.MinY > body.MaxY);
        Assert.True(tag.Bounds.MinY >= line.Bounds.MaxY);
    }

    [Fact]
    public void PinNumbers_AreDrawnPerPin_AndFollowTheProjectSetting()
    {
        Assert.Equal(["1", "2"], Texts(OneLamp(), SymbolTextKind.PinNumber).Select(t => t.Text).Order());

        Assert.Empty(Texts(WithDrawing(OneLamp(), new DrawingSettings { ShowPinNumbers = false }), SymbolTextKind.PinNumber));
    }

    [Theory]
    [InlineData(Rotation.R0)]
    [InlineData(Rotation.R90)]
    [InlineData(Rotation.R180)]
    [InlineData(Rotation.R270)]
    public void APinNumber_StaysBesideItsStub_InEveryRotation(Rotation rotation)
    {
        var document = OneLamp(rotation);
        var scene = SceneBuilder.Build(document.Sheets[S(1)], document, TestParts.Catalog);
        var pins = scene.Items.OfType<PinMarkerRenderItem>().ToDictionary(p => p.Pin.Pin);

        Assert.All(scene.Items.OfType<SymbolTextRenderItem>().Where(t => t.Kind == SymbolTextKind.PinNumber), number =>
        {
            var pin = pins[number.Text].Position;
            Assert.InRange(number.Position.X, pin.X - 2.5, pin.X + 2.5);
            Assert.InRange(number.Position.Y, pin.Y - 2.5, pin.Y + 2.5);
        });
    }

    [Fact]
    public void ASymbolAnchor_PlacesTheTag_AndAligns()
    {
        var (part, catalog) = TestParts.WithAnchors(TestParts.Lamp, "s", new SymbolAnchor(SymbolAnchorNames.Tag, new Point2(0, 10), HorizontalAlign.Right));
        var context = new CommandContext(catalog);
        var document = Empty();
        foreach (var command in new IDocumentCommand[]
        {
            new AddDevice(NewDevice(1, "E1", part.Id)),
            new AddSheet(NewSheet(1, 1)),
            new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "s", Position = new Point2(50, 50) }),
        })
        {
            document = command.Apply(document, context).Document!;
        }

        var tag = SceneBuilder.Build(document.Sheets[S(1)], document, catalog).Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);

        Assert.Equal(60, tag.Position.Y);
        Assert.True(tag.Bounds.MaxX <= 50 + 1e-6);
    }

    [Theory]
    [InlineData(false, Rotation.R0, true)]
    [InlineData(true, Rotation.R0, false)]
    [InlineData(false, Rotation.R180, false)]
    [InlineData(true, Rotation.R180, true)]
    public void AnAnchoredTag_ReversesItsAlignment_OnADrawingTurnedEndForEnd(bool mirrored, Rotation rotation, bool runsRight)
    {
        var (part, catalog) = TestParts.WithAnchors(TestParts.Lamp, "s", new SymbolAnchor(SymbolAnchorNames.Tag, new Point2(0, 10)));
        var document = PlacedWithPart(part, catalog, mirrored, rotation);

        var tag = SceneBuilder.Build(document.Sheets[S(1)], document, catalog).Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);

        Assert.Equal(50, runsRight ? tag.Bounds.MinX : tag.Bounds.MaxX, 6);
    }

    [Fact]
    public void AContactImage_SitsAtItsAnchor()
    {
        var (part, catalog) = TestParts.WithAnchors(TestParts.Lamp, "s", new SymbolAnchor(SymbolAnchorNames.Contacts, new Point2(0, 20)));
        var document = PlacedWithPart(part, catalog, mirrored: false, Rotation.R0);

        var line = SceneBuilder.Build(document.Sheets[S(1)], document, catalog, crossReferences: ContactImageOn(Sym(1))).Items.OfType<CrossReferenceRenderItem>().Single();

        Assert.Equal(new Point2(50, 70), line.Position);
    }

    [Fact]
    public void TheContactImage_ShowsTheKind_AndASpareContactAsADash()
    {
        // MD-04: "CO 30-87a-87 → 2.4C", a spare NO "NO 23-24 —".
        var (part, catalog) = TestParts.WithAnchors(TestParts.Lamp, "s", new SymbolAnchor(SymbolAnchorNames.Contacts, new Point2(0, 20)));
        var document = PlacedWithPart(part, catalog, mirrored: false, Rotation.R0);
        var image = ContactImageOn(Sym(1));
        var references = new CrossReferenceSet
        {
            DeviceReferences = [image.DeviceReferences[0] with
            {
                Contacts =
                [
                    new ContactImageLine("30-87a-87", new SheetZone(2, "4C"), Dcad.Engine.Devices.FunctionKind.Changeover),
                    new ContactImageLine("23-24", null, Dcad.Engine.Devices.FunctionKind.NormallyOpen),
                ],
            }],
            OffSheetReferences = [],
        };

        var texts = SceneBuilder.Build(document.Sheets[S(1)], document, catalog, crossReferences: references).Items.OfType<CrossReferenceRenderItem>().Select(t => t.Text).ToList();

        Assert.Equal(["CO 30-87a-87 → 2.4C", "NO 23-24 —"], texts);
    }

    [Fact]
    public void AnIoFunction_NamesItsChannel_BesideThePin()
    {
        // MD-14, ADR 0023: the ECU's output function on pin 12, whose channel is HS_03, reads "12 HS_03".
        var output = new LibrarySymbol
        {
            Id = SymbolRef.Parse("test/io-out"),
            Function = FunctionTypeId.Parse("dcad/io-do-hs"),
            Pins = [new LibrarySymbolPin("Q", Point2.Origin, Direction.Right)],
        };
        var ecu = TestParts.Lamp with
        {
            Id = PartId.Parse("test/ecu"),
            Group = ProductGroupId.Controller,
            ConnectionPoints = [new PortDef { Id = "X1", Pins = [new PinDef { Id = "12" }] }],
            Functions = [new PartFunction { Id = "hs3", Type = FunctionTypeId.Parse("dcad/io-do-hs"), Name = "HS_03", Symbol = output.Id, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("Q", new("X1", "12"))]) }],
        };
        var highSide = new FunctionDefinition { Id = FunctionTypeId.Parse("dcad/io-do-hs"), Points = ["Q"], Io = IoKind.HighSideOut };
        var catalog = new InMemoryPartCatalog([ecu], [output], functionTypes: [highSide]);
        var context = new CommandContext(catalog);
        var document = Empty();
        foreach (var command in new IDocumentCommand[]
        {
            new AddDevice(NewDevice(1, "A1", ecu.Id)),
            new AddSheet(NewSheet(1, 1)),
            new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "hs3", Position = new Point2(50, 50) }),
        })
        {
            document = command.Apply(document, context).Document!;
        }

        var pins = SceneBuilder.Build(document.Sheets[S(1)], document, catalog).Items.OfType<SymbolTextRenderItem>().Where(t => t.Kind == SymbolTextKind.PinNumber);

        Assert.Equal(["12 HS_03"], pins.Select(t => t.Text));
    }

    [Fact]
    public void DraggingTheTag_StoresWhereItsCentreLands_InTheSymbolsDrawing_AsOneCommand()
    {
        var document = OneLamp();
        var sheet = document.Sheets[S(1)];
        var scene = SceneBuilder.Build(sheet, document, TestParts.Catalog);
        var tag = scene.Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);
        var context = NewContext(document, sheet, scene);
        var tool = new SelectTool();
        var from = new Point2(tag.Position.X + 0.5, tag.Position.Y + 1);

        tool.PointerDown(context, from);
        tool.PointerMove(context, new Point2(from.X + 10, from.Y));
        Assert.NotNull(context.State.ToolPreview);
        tool.PointerUp(context, new Point2(from.X + 10, from.Y));

        var command = Assert.IsType<SetSymbolText>(Assert.Single(context.Commands));
        Assert.Equal(TextField.Tag, command.Field);
        var symbol = document.Run(command).Sheets[S(1)].Symbols[Sym(1)];
        var centre = tag.Bounds.Centre + new Point2(10, 0);
        Assert.Equal(symbol.ToSymbol(centre), symbol.Texts[TextField.Tag].At);
        var drawn = SceneBuilder.Build(document.Run(command).Sheets[S(1)], document.Run(command), TestParts.Catalog).Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);
        Assert.Equal(new Point2(tag.Position.X + 10, tag.Position.Y), drawn.Position);
        Assert.Null(context.State.ToolPreview);
    }

    [Fact]
    public void AShakyClickOnTheTag_SelectsTheSymbol_WithoutACommand()
    {
        var document = OneLamp();
        var sheet = document.Sheets[S(1)];
        var scene = SceneBuilder.Build(sheet, document, TestParts.Catalog);
        var tag = scene.Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);
        var context = NewContext(document, sheet, scene);
        var tool = new SelectTool();
        var at = new Point2(tag.Position.X + 0.5, tag.Position.Y + 1);

        tool.PointerDown(context, at);
        tool.PointerUp(context, new Point2(at.X + 0.1, at.Y)); // 1 px at this zoom

        Assert.Empty(context.Commands);
        Assert.Equal(EntityRef.Of(Sym(1)), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void CR22_AClickOnAText_PicksThatText_UntilTheSelectionChanges()
    {
        var document = OneLamp();
        var sheet = document.Sheets[S(1)];
        var scene = SceneBuilder.Build(sheet, document, TestParts.Catalog);
        var tag = scene.Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);
        var context = NewContext(document, sheet, scene);
        var tool = new SelectTool();
        var at = new Point2(tag.Position.X + 0.5, tag.Position.Y + 1);

        tool.PointerDown(context, at);
        tool.PointerUp(context, at);

        Assert.Equal(new TextPick(EntityRef.Of(Sym(1)), TextField.Tag), context.State.PickedText);
        Assert.Equal(context.State.PickedText, context.State.Snapshot().PickedText);
        context.State.ReplaceSelection([EntityRef.Of(Sym(1))]);
        Assert.Null(context.State.PickedText);
    }

    [Fact]
    public void CR22_AText_TakesItsFont_FrameAndMask_AndANarrowFontTakesLessRoom()
    {
        var document = OneLamp();
        var wide = Texts(With(document, TextField.Tag, new SymbolText { Style = new TextStyle { Font = TextFonts.JetBrainsMono, Frame = true, Mask = true } }), SymbolTextKind.Tag).Single();
        var narrow = Texts(With(document, TextField.Tag, new SymbolText { Style = new TextStyle { Font = TextFonts.RobotoCondensed } }), SymbolTextKind.Tag).Single();

        Assert.Equal((TextFonts.JetBrainsMono, true, true), (wide.Font, wide.Frame, wide.Mask));
        Assert.True(narrow.Bounds.Width < wide.Bounds.Width);
        Assert.NotSame(DrawingFonts.Regular, DrawingFonts.For(TextFonts.JetBrainsMono));
        Assert.True(DrawingFonts.For(TextFonts.RobotoCondensed).ContainsGlyphs("Đèn pha ỡ"));
        Assert.Same(DrawingFonts.Regular, DrawingFonts.For("No such font"));
    }

    [Theory]
    [InlineData(10, -0.3)] // beside the text, within the pick radius
    [InlineData(1, 0.5)] // on the text, too small to be drawn at this zoom
    public void ADragNotOnADrawnTag_IsASelectionWindow(double zoom, double offsetX)
    {
        var document = OneLamp();
        var sheet = document.Sheets[S(1)];
        var scene = SceneBuilder.Build(sheet, document, TestParts.Catalog);
        var tag = scene.Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);
        var context = NewContext(document, sheet, scene);
        context.State.Viewport = new Viewport(Point2.Origin, zoom, 800, 600);
        var tool = new SelectTool();
        var from = new Point2(tag.Position.X + offsetX, tag.Position.Y + 1);

        tool.PointerDown(context, from);
        tool.PointerUp(context, new Point2(from.X - 20, from.Y - 20));

        Assert.Empty(context.Commands);
    }

    [Fact]
    public void ClickingTheTag_SelectsTheSymbol_WithoutACommand()
    {
        var document = OneLamp();
        var sheet = document.Sheets[S(1)];
        var scene = SceneBuilder.Build(sheet, document, TestParts.Catalog);
        var tag = scene.Items.OfType<SymbolTextRenderItem>().Single(t => t.Kind == SymbolTextKind.Tag);
        var context = NewContext(document, sheet, scene);
        var tool = new SelectTool();
        var at = new Point2(tag.Position.X + 0.5, tag.Position.Y + 1);

        tool.PointerDown(context, at);
        tool.PointerUp(context, at);

        Assert.Empty(context.Commands);
        Assert.Equal(EntityRef.Of(Sym(1)), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void AWindow_SelectsASymbolByItsDrawing_EvenIfTheTagSticksOut()
    {
        var document = OneLamp();
        var sheet = document.Sheets[S(1)];
        var scene = SceneBuilder.Build(sheet, document, TestParts.Catalog);
        var body = scene.Items.OfType<SymbolRefRenderItem>().Single().Bounds;
        var context = NewContext(document, sheet, scene);
        var tool = new SelectTool();

        tool.PointerDown(context, new Point2(body.MinX - 1, body.MinY - 1));
        tool.PointerUp(context, new Point2(body.MaxX + 1, body.MaxY + 0.5));

        Assert.Equal(EntityRef.Of(Sym(1)), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void AWindow_SelectsASymbolByItsDrawing_EvenIfItsContactImageSticksOut()
    {
        var document = OneLamp();
        var sheet = document.Sheets[S(1)];
        var scene = SceneBuilder.Build(sheet, document, TestParts.Catalog, crossReferences: ContactImageOn(Sym(1)));
        var body = scene.Items.OfType<SymbolRefRenderItem>().Single().Bounds;
        var context = NewContext(document, sheet, scene);
        var tool = new SelectTool();

        tool.PointerDown(context, new Point2(body.MinX - 1, body.MinY - 0.5));
        tool.PointerUp(context, new Point2(body.MaxX + 1, body.MaxY + 0.5));

        Assert.Equal(EntityRef.Of(Sym(1)), Assert.Single(context.State.Selected));
    }

    [Fact]
    public void AFreePinMarker_IsNotPrinted()
    {
        var pin = new PinMarkerRenderItem { Owner = default, Bounds = new Rect2(0, 0, 0, 0), Pin = new("P", "1"), Position = new Point2(0, 0) };
        using var bitmap = new SKBitmap(100, 100);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);

        Renderer.DrawBase(canvas, new Viewport(new Point2(0, 0), 10, 100, 100), new Scene([pin]), RenderOptions.Print);

        Assert.All(bitmap.Pixels, p => Assert.Equal(SKColors.White, p));
    }

    private static ProjectDocument PlacedWithPart(Part part, InMemoryPartCatalog catalog, bool mirrored, Rotation rotation)
    {
        var context = new CommandContext(catalog);
        var document = Empty();
        foreach (var command in new IDocumentCommand[]
        {
            new AddDevice(NewDevice(1, "E1", part.Id)),
            new AddSheet(NewSheet(1, 1)),
            new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Function = "s", Position = new Point2(50, 50), Mirrored = mirrored, Rotation = rotation }),
        })
        {
            document = command.Apply(document, context).Document!;
        }

        return document;
    }

    private static CrossReferenceSet ContactImageOn(SymbolInstanceId symbol) => new()
    {
        DeviceReferences =
        [
            new DeviceCrossReference
            {
                SymbolInstance = symbol,
                Device = D(1),
                Location = new SheetZone(1, "1A"),
                Others = [new SheetZone(2, "4C")],
                Contacts = [new ContactImageLine("30-87", new SheetZone(2, "4C"))],
            },
        ],
        OffSheetReferences = [],
    };

    private static ToolContext NewContext(ProjectDocument document, Sheet sheet, Scene scene) => new()
    {
        Document = document,
        SheetId = sheet.Id,
        Scene = scene,
        State = new InteractionState(new Viewport(Point2.Origin, 10, 800, 600)),
    };

    [Fact]
    public void CR21_ATextIsDrawnInItsStyle_AndTheColumnUnderTheTagMakesRoomForAHighLine()
    {
        var document = Showing(Showing(OneLamp(), TextField.Description), TextField.Part);
        var plain = Texts(document, SymbolTextKind.Property).ToList();

        var styled = With(document, TextField.Description, new SymbolText { Shown = true, Rotation = Rotation.R180, Style = new TextStyle { HeightMm = 5, Color = 0xC00000, Bold = true } });
        var lines = Texts(styled, SymbolTextKind.Property).ToList();

        var description = lines.Single(l => l.Field == TextField.Description);
        Assert.Equal((5.0, (uint?)0xC00000, true, Rotation.R180), (description.HeightMm, description.Color, description.Bold, description.Rotation));
        Assert.Equal(plain.Single(l => l.Field == TextField.Part).Position, lines.Single(l => l.Field == TextField.Part).Position); // the last line stays on the body
        Assert.True(Texts(styled, SymbolTextKind.Tag).Single().Position.Y > Texts(document, SymbolTextKind.Tag).Single().Position.Y); // the higher line raises the tag
    }
}
