// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Canvas.Avalonia;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Modules.Schematic.Pages.Boxes;

namespace Dcad.App.Tests;

/// <summary>CR-50 in the app's own window: a controller with many channels is drawn as boxes, some channels on each page.</summary>
[Collection(nameof(AppLanguage))]
public sealed class ChannelBoxWorkflowTests
{
    private const string Controller = "PLACEPART ifm/cr711s";

    private static void Click(SheetEditorViewModel page, double x, double y)
    {
        page.PointerMove(new Point2(x, y));
        page.PointerDown(new Point2(x, y));
        page.PointerUp(new Point2(x, y));
        WholeAppRun.Settle();
    }

    private static (DocumentStore Store, SchematicPages Pages, SheetEditorViewModel Page) Open(WholeAppRun app)
    {
        WholeAppRun.Wait(app.Library.ReloadAsync());
        var store = new DocumentStore(ProjectDocument.Create("Machine", DateTimeOffset.UnixEpoch), new CommandContext(app.Library.Catalog));
        foreach (var number in new[] { 1, 2 })
        {
            Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = number, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        }

        app.Shell.Session.Store = store;
        WholeAppRun.Settle();
        var pages = SchematicPages.For(app.Shell.Host);
        return (store, pages, Page(pages, store, 1));
    }

    private static SheetEditorViewModel Page(SchematicPages pages, DocumentStore store, int number)
    {
        pages.Open(store.Current.Sheets.Values.Single(s => s.Number == number).Id);
        WholeAppRun.Settle();
        return pages.Active!;
    }

    private static void Tick(ChannelBoxViewModel dialog, params string[] channels)
    {
        foreach (var channel in channels)
        {
            dialog.Rows.Single(r => r.Id == channel).IsInBox = true;
        }
    }

    private static void Select(SheetEditorViewModel page, params SymbolInstanceId[] symbols) => page.State.ReplaceSelection(symbols.Select(s => EntityRef.Of(s)));

    private static SymbolInstance BoxOn(DocumentStore store, SheetEditorViewModel page) => store.Current.Sheets[page.SheetId].Symbols.Values.Single(s => s.Box.Count > 1);

    private static Point2 PinOf(SheetEditorViewModel page, string pin) => page.Scene.Items.OfType<PinMarkerRenderItem>().Single(p => p.Pin.Pin == pin).Position;

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("vi")]
    public void AController_IsDrawnAsABoxOnEachPage_WithOtherChannels(string language)
    {
        using var app = new WholeAppRun(language, "box");
        var (store, pages, page) = Open(app);

        app.Answer<ChannelBoxViewModel>(d =>
        {
            Assert.False(d.HasDeviceChoice); // no controller yet: a new one
            Assert.False(d.AcceptCommand.CanExecute(null));
            Tick(d, "supply", "supply-out0", "gnd1");
            d.GroupIndex = (int)ChannelGroup.Inputs;
            d.AddNextCommand.Execute(null);
            d.GroupIndex = (int)ChannelGroup.Outputs;
            d.AddNextCommand.Execute(null);
            Assert.Equal(19, d.InBox.Count);
            Assert.NotNull(d.Preview);
            d.AcceptCommand.Execute(null);
        });
        app.Run(Controller);
        WholeAppRun.Wait(app.Shown);
        Click(page, 100, 230);
        page.ZoomToContent();
        app.Look("box on page 1");

        var plc = Assert.Single(store.Current.Devices.Values);
        Assert.Equal(19, BoxOn(store, page).Box.Count);
        Assert.IsType<SelectTool>(page.ActiveTool); // a channel is drawn once: the box is not placed again

        // Page 2 goes on with the same controller; what page 1 draws is greyed, with its place.
        page = Page(pages, store, 2);
        app.Answers.Enqueue(dialog =>
        {
            var d = Assert.IsType<ChannelBoxViewModel>(dialog.DataContext);
            Assert.Equal(plc.Id, d.SelectedDevice.Device);
            Assert.True(d.HasDeviceChoice);
            var drawn = d.Rows.Single(r => r.Id == "supply");
            Assert.False(drawn.CanChoose);
            Assert.StartsWith("1.", drawn.Place, StringComparison.Ordinal);
            d.GroupIndex = (int)ChannelGroup.Inputs;
            d.AddNextCommand.Execute(null);
            Tick(d, "in0300");
            d.GroupIndex = (int)ChannelGroup.Networks;
            Tick(d, "can0");
            d.GroupIndex = (int)ChannelGroup.Inputs;
            d.SelectedInBox = d.InBox[^1];
            WholeAppRun.Settle();
            app.Look(dialog, "channels chosen");
            d.AcceptCommand.Execute(null);
            return Task.CompletedTask;
        });
        app.Run(Controller);
        WholeAppRun.Wait(app.Shown);
        Click(page, 100, 230);
        page.ZoomToContent();
        app.Look("box on page 2");

        Assert.Single(store.Current.Devices);
        var other = BoxOn(store, page);
        Assert.Equal(10, other.Box.Count);
        Assert.Empty(other.Functions.Intersect(store.Current.Sheets.Values.Single(s => s.Number == 1).Symbols.Values.Single().Functions));
        Assert.Contains(page.Scene.Items.OfType<CrossReferenceRenderItem>(), r => r.Text?.Contains("1.", StringComparison.Ordinal) == true);

        Select(page, other.Id);
        app.Look("box selected");
        Assert.False(page.RotateSelection());
        Assert.Contains(PageContextMenu.Entries(app.Shell.Host, page), e => e.CommandLine == "CHANNELBOX");
        Assert.Empty(app.Wrong);
    }

    [AvaloniaFact]
    public void ABoxOnThePage_IsChangedByADoubleClick_OrFromProperties()
    {
        using var app = new WholeAppRun("en", "box-change");
        var (store, _, page) = Open(app);
        app.Answer<ChannelBoxViewModel>(d =>
        {
            Tick(d, "in0100", "in0101", "in0102");
            d.AcceptCommand.Execute(null);
        });
        app.Run(Controller);
        WholeAppRun.Wait(app.Shown);
        Click(page, 100, 230);
        page.ZoomToContent();
        WholeAppRun.Settle();

        // The mouse itself, on the canvas of the window. The headless mouse takes the time when a press is handled: the box is picked before,
        // so the first press is not followed by its Properties, which would make the second one too late for a double click.
        Select(page, BoxOn(store, page).Id);
        WholeAppRun.Settle();
        var canvas = app.Window.GetVisualDescendants().OfType<CadCanvasControl>().Single(c => c.IsEffectivelyVisible && c.FindAncestorOfType<SheetView>() is not null);
        var onCanvas = canvas.Viewport.WorldToScreen(BoxOn(store, page).Position + new Point2(25, -20));
        var at = canvas.TranslatePoint(new Avalonia.Point(onCanvas.X, onCanvas.Y), app.Window)!.Value;
        app.Answer<ChannelBoxViewModel>(d =>
        {
            Assert.Equal(3, d.InBox.Count);
            Tick(d, "in0103");
            d.Rows.Single(r => r.Id == "in0101").IsInBox = false;
            d.AcceptCommand.Execute(null);
        });
        for (var i = 0; i < 2; i++)
        {
            app.Window.MouseDown(at, MouseButton.Left);
            app.Window.MouseUp(at, MouseButton.Left);
        }

        WholeAppRun.Settle();
        WholeAppRun.Wait(app.Shown);
        Assert.Equal(["in0100", "in0102", "in0103"], BoxOn(store, page).Functions);

        Select(page, BoxOn(store, page).Id);
        WholeAppRun.Settle();
        app.Answer<ChannelBoxViewModel>(d =>
        {
            Tick(d, "in0101");
            d.AcceptCommand.Execute(null);
        });
        app.Shell.Properties.Actions[0].Run.Execute(null);
        WholeAppRun.Settle();
        WholeAppRun.Wait(app.Shown);
        Assert.Equal(["in0100", "in0102", "in0103", "in0101"], BoxOn(store, page).Functions);
        Assert.Equal("CHANNELBOX", PageContextMenu.Entries(app.Shell.Host, page)[0].CommandLine);
    }

    /// <summary>Picking a controller took seconds: every row made every kind of editor, for each field of each channel.</summary>
    [AvaloniaFact]
    public void PickingAController_LaysOutFewEditors()
    {
        using var app = new WholeAppRun("en", "box-properties");
        var (store, _, page) = Open(app);
        app.Answer<ChannelBoxViewModel>(d =>
        {
            Tick(d, "in0100", "in0101");
            d.AcceptCommand.Execute(null);
        });
        app.Run(Controller);
        WholeAppRun.Wait(app.Shown);
        Click(page, 100, 230);
        Select(page, BoxOn(store, page).Id);
        WholeAppRun.Settle();

        var column = app.Window.GetVisualDescendants().OfType<PropertiesPaneView>().Single();
        int Rows() => column.GetVisualDescendants().OfType<PropertyFieldList>().Sum(l => l.GetVisualDescendants().OfType<ContentControl>().Count(c => c.Content is PropertyFieldViewModel && c.IsVisible));
        var technical = app.Shell.Properties.Sections.Single(s => s.Fields.Count > 100);
        var others = app.Shell.Properties.Sections.Where(s => s != technical && s.IsExpanded).Sum(s => s.Fields.Count);
        technical.IsExpanded = false;
        WholeAppRun.Settle();
        Assert.Equal(others, Rows()); // one editor a row, none for what is folded
        Assert.True(column.GetVisualDescendants().OfType<ComboBox>().Count() <= others);

        technical.IsExpanded = true;
        WholeAppRun.Settle();
        Assert.InRange(Rows(), others + 1, others + (technical.Fields.Count / 2)); // the rows in view
        technical.IsExpanded = false;
    }

    [AvaloniaFact]
    public void Channels_MoveIntoABox_AndOutOfIt_WithTheirWires()
    {
        using var app = new WholeAppRun("en", "box-wires");
        var (store, _, page) = Open(app);
        app.Answer<ChannelBoxViewModel>(d => d.OneByOneCommand.Execute(null));
        app.Run(Controller);
        WholeAppRun.Wait(app.Shown);
        Click(page, 60, 60); // the supply, alone
        var plc = store.Current.Devices.Values.Single();
        app.Run($"PLACEDEVICE {plc.Tag} in0100");
        Click(page, 150, 150);
        page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/lamp"));
        Click(page, 60, 150);
        page.UseWire();
        var (from, to) = (PinOf(page, "63"), page.Scene.Items.OfType<PinMarkerRenderItem>().First(p => p.Pin.Port == "P" && p.Position.X < 80 && p.Position.Y > 100).Position);
        Click(page, from.X, from.Y);
        Click(page, to.X, to.Y);
        page.UseSelect();
        var wire = Assert.Single(store.Current.Wires.Values);

        // CR-51: one channel is a card that says what it is; its pin points down, and R turns the pin, not the texts. The wire follows.
        var card = store.Current.Sheets[page.SheetId].Symbols.Values.Single(s => s.Only == "in0100");
        Assert.True(card.IsBox);
        Assert.Contains(page.Scene.Items.OfType<SymbolTextRenderItem>(), x => x.Owner == EntityRef.Of(card.Id) && x.Text == "IN0100");
        Select(page, card.Id);
        WholeAppRun.Settle();
        var channel = app.Shell.Properties.Sections.Single(s => s.Title == "I/O channel");
        channel.Fields.Single(f => f.Label == "Signal").Value = "OIL_PRESSURE";
        channel.Fields.Single(f => f.Label == "Load").Value = store.Current.Devices.Values.Single(d => d.Id != plc.Id).Tag;
        app.Look("card");
        Assert.Contains(page.Scene.Items.OfType<SymbolTextRenderItem>(), x => x.Owner == EntityRef.Of(card.Id) && x.Text == "OIL_PRESSURE");
        Assert.True(page.RotateSelection());
        var turned = store.Current.Sheets[page.SheetId].Symbols[card.Id];
        Assert.Equal((Rotation.R0, BoxSide.Right), (turned.Rotation, turned.Box[0].Side));
        app.Look("card turned");
        Assert.True(store.Undo());

        // Given more channels, the card grows into a box where it stands, with its wire.
        var alone = store.Current.Sheets[page.SheetId].Symbols.Values.Single(s => s.Only == "in0100");
        Select(page, alone.Id);
        app.Answer<ChannelBoxViewModel>(d =>
        {
            Assert.Equal(["in0100"], d.InBox.Select(r => r.Id));
            Tick(d, "in0101", "out0000");
            d.AcceptCommand.Execute(null);
        });
        app.Run("CHANNELBOX");
        WholeAppRun.Wait(app.Shown);
        var box = BoxOn(store, page);
        Assert.Equal(["in0100", "in0101", "out0000"], box.Functions);
        Assert.Equal((alone.Id, alone.Position), (box.Id, box.Position));
        Assert.Equal(wire, Assert.Single(store.Current.Wires.Values));
        Assert.Single(store.Current.Sheets[page.SheetId].WireGraphics);

        // Taken out with its wire: asked, then drawn alone beside the box.
        Select(page, box.Id);
        app.Answer<ChannelBoxViewModel>(d =>
        {
            d.InBox.Single(r => r.Id == "in0100").IsInBox = false;
            d.AcceptCommand.Execute(null);
            Assert.True(d.IsAsking);
            Assert.Null(d.Result);
            Assert.True(d.CanDrawAlone);
            d.DrawAloneCommand.Execute(null);
        });
        app.Run("CHANNELBOX");
        WholeAppRun.Wait(app.Shown);
        page.ZoomToContent();
        app.Look("taken out");
        Assert.Equal(["in0101", "out0000"], BoxOn(store, page).Functions);
        var taken = store.Current.Sheets[page.SheetId].Symbols.Values.Single(s => s.Only == "in0100");
        Rect2 BodyOf(SymbolInstanceId id) => page.Scene.Items.OfType<SymbolRefRenderItem>().Single(i => i.Owner == EntityRef.Of(id)).Bounds;
        Assert.True(BodyOf(taken.Id).MaxX < BodyOf(box.Id).MinX, "the channel taken out lies on the box");
        Assert.Equal(wire, Assert.Single(store.Current.Wires.Values));

        Assert.True(store.Undo());
        Assert.Equal(["in0100", "in0101", "out0000"], BoxOn(store, page).Functions);
    }
}
