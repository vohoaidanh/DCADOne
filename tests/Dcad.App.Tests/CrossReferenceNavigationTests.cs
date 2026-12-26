// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

public sealed class CrossReferenceNavigationTests
{
    private sealed record MultiSheetSetup(
        MainWindowViewModel Shell,
        DocumentStore Store,
        SheetId Sheet1,
        SheetId Sheet2,
        DeviceId RelayK1,
        SymbolInstanceId K1Coil,
        SymbolInstanceId K1Contact,
        WireId Wire1,
        WireGraphicId Graphic1,
        WireGraphicId Graphic2);

    private static MultiSheetSetup CreateSetup()
    {
        var (s1, s2) = (SheetId.New(), SheetId.New());
        var k1 = DeviceId.New();
        var coil = SymbolInstanceId.New();
        var contact = SymbolInstanceId.New();
        var wire1 = WireId.New();
        var g1 = WireGraphicId.New();
        var g2 = WireGraphicId.New();

        var store = new DocumentStore(ProjectDocument.Create("XRefTest", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var commands = new List<IDocumentCommand>
        {
            new AddDevice(new Device { Id = k1, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id) }),
            new AddSheet(new Sheet { Id = s1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId, Title = "Control" }),
            new AddSheet(new Sheet { Id = s2, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId, Title = "Power" }),
            new PlaceSymbol(s1, new SymbolInstance { Id = coil, DeviceId = k1, Position = new Point2(100, 150) }),
            new PlaceSymbol(s2, new SymbolInstance { Id = contact, DeviceId = k1, Position = new Point2(200, 150) }),
            new AddWire(new Wire
            {
                Id = wire1,
                Number = "101",
                A = new PinRef(k1, new LocalPinRef("P", "85")),
                B = new PinRef(k1, new LocalPinRef("P", "30")),
                CsaMm2 = 0.5,
                Color = "RD",
            }),
            new AddWireGraphic(s1, new WireGraphic
            {
                Id = g1,
                WireId = wire1,
                Start = new PinGraphicAnchor(coil, new LocalPinRef("P", "85")),
                End = new OffSheetAnchor(new Point2(380, 150), Direction.Right),
            }),
            new AddWireGraphic(s2, new WireGraphic
            {
                Id = g2,
                WireId = wire1,
                Start = new OffSheetAnchor(new Point2(40, 150), Direction.Left),
                End = new PinGraphicAnchor(contact, new LocalPinRef("P", "30")),
            }),
        };

        foreach (var cmd in commands)
        {
            var res = store.Execute(cmd);
            Assert.True(res.Succeeded, $"{cmd.Description}: {string.Join("; ", res.Errors.Select(e => e.Message))}");
        }

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-xref-tests", Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return new MultiSheetSetup(shell, store, s1, s2, k1, coil, contact, wire1, g1, g2);
    }

    [AvaloniaFact]
    public void XR05_XR06_NavigationHistory_BackAndForwardWorks()
    {
        var setup = CreateSetup();
        var pages = SchematicPages.For(setup.Shell.Host);

        // Open sheet 1
        var editor1 = pages.Open(setup.Sheet1);
        Assert.NotNull(editor1);
        Assert.Equal(setup.Sheet1, pages.Active?.SheetId);

        // Navigate to sheet 2
        var targetPos = new Point2(200, 150);
        var targetEntity = EntityRef.Of(setup.K1Contact);
        var navResult = pages.Navigation.NavigateTo(setup.Sheet2, targetPos, targetEntity);
        Assert.True(navResult);
        Assert.Equal(setup.Sheet2, pages.Active?.SheetId);
        Assert.True(pages.Navigation.CanNavigateBack);
        Assert.False(pages.Navigation.CanNavigateForward);

        // Navigate Back to sheet 1
        var backResult = pages.Navigation.NavigateBack();
        Assert.True(backResult);
        Assert.Equal(setup.Sheet1, pages.Active?.SheetId);
        Assert.False(pages.Navigation.CanNavigateBack);
        Assert.True(pages.Navigation.CanNavigateForward);

        // Navigate Forward to sheet 2
        var fwdResult = pages.Navigation.NavigateForward();
        Assert.True(fwdResult);
        Assert.Equal(setup.Sheet2, pages.Active?.SheetId);
        Assert.True(pages.Navigation.CanNavigateBack);
        Assert.False(pages.Navigation.CanNavigateForward);

        // CR-58: the buttons on View do the same.
        setup.Shell.Ribbon.FindItem("SR-VIEW-13")!.Command.Execute(null);
        Assert.Equal(setup.Sheet1, pages.Active?.SheetId);
        setup.Shell.Ribbon.FindItem("SR-VIEW-14")!.Command.Execute(null);
        Assert.Equal(setup.Sheet2, pages.Active?.SheetId);
    }

    [AvaloniaFact]
    public void AJumpOnTheSecondPressOfADoubleClick_EndsThatPress_SoTheSelectionStaysWhereItWas()
    {
        var setup = CreateSetup();
        var pages = SchematicPages.For(setup.Shell.Host);
        var editor = pages.Open(setup.Sheet1)!;
        editor.Select(EntityRef.Of(setup.K1Coil));
        var before = setup.Store.Current.Sheets[setup.Sheet1].Symbols[setup.K1Coil].Position;

        editor.PointerDown(before); // the second press of the double click, on the selected coil
        Assert.True(pages.Navigation.NavigateTo(setup.Sheet1, new Point2(350, 250)));
        editor.PointerMove(new Point2(before.X + 120, before.Y + 60)); // the view moved: the held button is far off now
        editor.PointerUp(new Point2(before.X + 120, before.Y + 60));

        Assert.Equal(before, setup.Store.Current.Sheets[setup.Sheet1].Symbols[setup.K1Coil].Position);
    }

    [AvaloniaFact]
    public void XR07_DeviceLocationsViewModel_ListsAllSymbolsWithPageAndZone()
    {
        var setup = CreateSetup();
        var vm = new DeviceLocationsViewModel(setup.Store, setup.RelayK1, setup.Sheet1, setup.K1Coil);

        Assert.Equal("K1", vm.DeviceTag);
        Assert.NotNull(vm.SelectedLocation);
        Assert.Equal(2, vm.Locations.Count);

        var loc1 = vm.Locations.FirstOrDefault(l => l.SheetId == setup.Sheet1);
        var loc2 = vm.Locations.FirstOrDefault(l => l.SheetId == setup.Sheet2);

        Assert.NotNull(loc1);
        Assert.NotNull(loc2);

        Assert.Equal(1, loc1.SheetNumber);
        Assert.Equal("Control", loc1.SheetTitle);
        Assert.Equal("Primary", loc1.Role);
        Assert.True(loc1.IsCurrent);

        Assert.Equal(2, loc2.SheetNumber);
        Assert.Equal("Power", loc2.SheetTitle);
        Assert.Equal("Primary", loc2.Role);
        Assert.False(loc2.IsCurrent);

        // Trigger GoTo
        vm.SelectedLocation = loc2;
        DeviceLocationRow? jumped = null;
        vm.JumpRequested += (_, row) => jumped = row;
        vm.GoToCommand.Execute(null);

        Assert.Same(loc2, jumped);
    }

    [AvaloniaFact]
    public void XR05_GoToRelated_And_GoToOtherEnd_NavigateAcrossSheets()
    {
        var setup = CreateSetup();
        var pages = SchematicPages.For(setup.Shell.Host);

        // Open sheet 1 and select the coil
        var editor1 = pages.Open(setup.Sheet1)!;
        editor1.Select(EntityRef.Of(setup.K1Coil));

        // GoToRelated jumps to contact on sheet 2
        var jumpResult = pages.Navigation.GoToRelated();
        Assert.True(jumpResult);
        Assert.Equal(setup.Sheet2, pages.Active?.SheetId);

        // From sheet 2, GoToRelated jumps back to coil on sheet 1
        var jumpBack = pages.Navigation.GoToRelated();
        Assert.True(jumpBack);
        Assert.Equal(setup.Sheet1, pages.Active?.SheetId);

        // Select the off-sheet wire
        editor1.Select(EntityRef.Of(setup.Wire1));
        var wireJump = pages.Navigation.GoToOtherEnd();
        Assert.True(wireJump);
        Assert.Equal(setup.Sheet2, pages.Active?.SheetId);
    }

    private static Scene BuildSceneWithXrefs(MultiSheetSetup setup, SheetId sheetId, IPartCatalog catalog)
    {
        var doc = setup.Store.Current;
        var xrefs = CrossReferenceBuilder.Build(doc, catalog);
        return SceneBuilder.Build(doc.Sheets[sheetId], doc, catalog, crossReferences: xrefs);
    }

    [AvaloniaFact]
    public void XR08_CrossReferences_UpdateLive_OnRenumberAndMove()
    {
        var setup = CreateSetup();
        var catalog = TestParts.Catalog;

        // Build initial scenes
        var scene1 = BuildSceneWithXrefs(setup, setup.Sheet1, catalog);
        var xref1 = scene1.Items.OfType<CrossReferenceRenderItem>().FirstOrDefault(x => !x.IsUnresolved);
        Assert.NotNull(xref1);
        Assert.StartsWith("2.", xref1.Text); // Sheet 2

        // 1. Renumber sheets: Sheet 2 becomes page 5
        setup.Store.Execute(new RenumberSheets(Core.Collections.ValueDictionary.Create(new Dictionary<SheetId, int>
        {
            [setup.Sheet1] = 1,
            [setup.Sheet2] = 5,
        })));

        var updatedScene1 = BuildSceneWithXrefs(setup, setup.Sheet1, catalog);
        var updatedXref1 = updatedScene1.Items.OfType<CrossReferenceRenderItem>().FirstOrDefault(x => !x.IsUnresolved);
        Assert.NotNull(updatedXref1);
        Assert.StartsWith("5.", updatedXref1.Text);

        // 2. Change CrossReferenceFormat setting to XrefEplan ("/{sheet}.{column}")
        setup.Store.Execute(new UpdateSettings(setup.Store.Current.Settings with
        {
            Drawing = setup.Store.Current.Settings.Drawing with { CrossReferenceFormat = DrawingSettings.XrefEplan }
        }));

        var formattedScene = BuildSceneWithXrefs(setup, setup.Sheet1, catalog);
        var formattedXref = formattedScene.Items.OfType<CrossReferenceRenderItem>().FirstOrDefault(x => !x.IsUnresolved);
        Assert.NotNull(formattedXref);
        Assert.StartsWith("/5.", formattedXref.Text);
    }

    [AvaloniaFact]
    public void U3_8_RibbonButtons_AreBoundCorrectly()
    {
        var setup = CreateSetup();
        Assert.Equal("SHOWLOCATIONS", setup.Shell.Ribbon.FindItem("SR-DEV-05")?.CommandName);
        Assert.Equal("GOTORELATED", setup.Shell.Ribbon.FindItem("SR-DEV-07")?.CommandName);
        Assert.Equal("GOTOOTHEREND", setup.Shell.Ribbon.FindItem("SR-WT-09")?.CommandName);
    }
}
