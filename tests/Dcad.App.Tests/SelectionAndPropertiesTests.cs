// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Localization;
using Dcad.App.Selection;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Library;

namespace Dcad.App.Tests;

/// <summary>
/// M5-T9 (selection by entity id across the Project panel, Devices grid and every sheet canvas) and M5-T8
/// (the Properties panel edits what is selected, every edit one undo step).
/// </summary>
public sealed class SelectionAndPropertiesTests
{
    private sealed class FakeProjectDialogService : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    private sealed class Setup
    {
        public required DocumentStore Store { get; init; }

        public required SelectionModel Selection { get; init; }

        public required DesignTabViewModel Tree { get; init; }

        public required ProjectTabViewModel Pages { get; init; }

        public required DeviceGridViewModel Grid { get; init; }

        public required PropertiesViewModel Properties { get; init; }

        public required SheetEditorViewModel Editor1 { get; init; }

        public required SheetEditorViewModel Editor2 { get; init; }

        public required WireDefaults WireDefaults { get; init; }

        public DeviceId E1 { get; init; }

        public DeviceId E2 { get; init; }

        public SymbolInstanceId E1OnSheet1 { get; init; }

        public SymbolInstanceId E1SecondOnSheet1 { get; init; }

        public SymbolInstanceId E1OnSheet2 { get; init; }

        public WireId Wire { get; init; }

        public PropertyFieldViewModel Field(string section, string label) =>
            Properties.Sections.Single(s => s.Title.StartsWith(section, StringComparison.Ordinal)).Fields.Single(f => f.Label == label);
    }

    /// <summary>E1 has two symbols on sheet 1 and one on sheet 2; E2 one on sheet 1; wire 1 runs E1.X1.1 - E2.X1.1 on sheet 1.</summary>
    private static Setup NewSetup()
    {
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var session = new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path)) { Store = store };
        var selection = new SelectionModel();
        selection.Attach(store);
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        var (s1a, s1b, s2, e2s) = (SymbolInstanceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New());
        var wire = WireId.New();
        var sheet1 = SheetId.New();
        var sheet2 = SheetId.New();
        foreach (var command in new IDocumentCommand[]
        {
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id), Description = "Left" }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id), Description = "Right" }),
            new AddSheet(new Sheet { Id = sheet1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddSheet(new Sheet { Id = sheet2, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new PlaceSymbol(sheet1, new SymbolInstance { Id = s1a, DeviceId = e1, Position = new Point2(50, 50) }),
            new PlaceSymbol(sheet1, new SymbolInstance { Id = s1b, DeviceId = e1, Position = new Point2(50, 150) }),
            new PlaceSymbol(sheet1, new SymbolInstance { Id = e2s, DeviceId = e2, Position = new Point2(200, 50) }),
            new PlaceSymbol(sheet2, new SymbolInstance { Id = s2, DeviceId = e1, Position = new Point2(80, 80) }),
            new AddWire(new Wire { Id = wire, Number = "1", A = new PinRef(e1, "X1", "1"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 0.5, Color = "BK" }),
            new AddWireGraphic(sheet1, new WireGraphic
            {
                Id = WireGraphicId.New(),
                WireId = wire,
                Start = new PinGraphicAnchor(s1a, new LocalPinRef("X1", "1")),
                End = new PinGraphicAnchor(e2s, new LocalPinRef("X1", "1")),
            }),
        })
        {
            Assert.True(store.Execute(command).Succeeded, command.Description);
        }

        var host = ShellTestExtensions.Host(session, selection);
        var wireDefaults = SchematicPages.For(host).WireDefaults;
        return new Setup
        {
            WireDefaults = wireDefaults,
            Store = store,
            Selection = selection,
            Tree = new DesignTabViewModel(host),
            Pages = new ProjectTabViewModel(host, _ => { }),
            Grid = new DeviceGridViewModel(host),
            Properties = ShellTestExtensions.Properties(session, selection, host),
            Editor1 = new SheetEditorViewModel(store, sheet1, new WireDefaults(), host.Selection),
            Editor2 = new SheetEditorViewModel(store, sheet2, new WireDefaults(), host.Selection),
            E1 = e1,
            E2 = e2,
            E1OnSheet1 = s1a,
            E1SecondOnSheet1 = s1b,
            E1OnSheet2 = s2,
            Wire = wire,
        };
    }

    // M5-T9: selection sync

    [Fact]
    public void PickingASymbolOnOneCanvas_HighlightsTheDeviceInEveryOtherView()
    {
        var s = NewSetup();

        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.E1OnSheet1)]);

        Assert.Equal([s.E1], s.Selection.Current.Devices);
        Assert.Equal([s.E1OnSheet1], s.Selection.Current.Symbols);
        Assert.Equal([EntityRef.Of(s.E1OnSheet2)], s.Editor2.State.Selected);
        Assert.Equal("E1", Assert.Single(s.Grid.SelectedRows).Tag);
        Assert.Equal(s.E1, s.Tree.SelectedDevice?.Id);

        // The origin canvas keeps exactly what the user picked (no feedback adding E1's other symbol).
        Assert.Equal([EntityRef.Of(s.E1OnSheet1)], s.Editor1.State.Selected);
    }

    /// <summary>CR-54: a device with no part says what wires land on; one with a part has it from the part and shows no field.</summary>
    [Fact]
    public void WhatWiresLandOn_IsAFieldOfADeviceWithNoPart()
    {
        var s = NewSetup();
        var bare = DeviceId.New();
        Assert.True(s.Store.Execute(new AddDevice(new Device
        {
            Id = bare,
            Tag = "G1",
            Functions = ValueDictionary<string, DeviceFunction>.Empty.SetItem("f1", new DeviceFunction
            {
                Type = FunctionTypes.BlackBox,
                Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem("1", new LocalPinRef("P", "1")),
            }),
        })).Succeeded);

        s.Tree.SelectDevice(bare);
        var field = s.Field(SchematicStrings.PropertiesDeviceMore, SchematicStrings.DeviceConnection);
        Assert.Equal(SchematicStrings.ConnectionConnector, field.Value);

        field.Value = SchematicStrings.ConnectionStud;
        Assert.Equal(PortKind.Stud, s.Store.Current.Devices[bare].Connection);

        s.Field(SchematicStrings.PropertiesDeviceMore, SchematicStrings.DeviceConnection).Value = SchematicStrings.ConnectionConnector;
        Assert.Null(s.Store.Current.Devices[bare].Connection);

        s.Tree.SelectDevice(s.E1);
        Assert.DoesNotContain(s.Properties.Sections.SelectMany(x => x.Fields), f => f.Label == SchematicStrings.DeviceConnection);
    }

    [Fact]
    public void PickingADeviceInTheProjectPanel_HighlightsAllItsSymbolsOnAllSheets_AndItsGridRow()
    {
        var s = NewSetup();

        s.Tree.SelectDevice(s.E1);

        Assert.Equal(new HashSet<EntityRef> { EntityRef.Of(s.E1OnSheet1), EntityRef.Of(s.E1SecondOnSheet1) }, s.Editor1.State.Selected);
        Assert.Equal([EntityRef.Of(s.E1OnSheet2)], s.Editor2.State.Selected);
        Assert.Equal("E1", Assert.Single(s.Grid.SelectedRows).Tag);
        Assert.Empty(s.Selection.Current.Symbols);
    }

    [Fact]
    public void SelectingGridRows_HighlightsTheirSymbols_AndClearsWhenDeselected()
    {
        var s = NewSetup();

        s.Grid.SelectRows(s.Grid.Rows);

        Assert.Equal(3, s.Editor1.State.Selected.Count);
        Assert.Null(s.Tree.SelectedDevice); // two devices: the single-select tree shows none

        s.Grid.SelectRows([]);
        Assert.Empty(s.Editor1.State.Selected);
        Assert.Empty(s.Editor2.State.Selected);
    }

    [Fact]
    public void ASelectedWire_IsShownOnEverySheetItIsDrawnOn()
    {
        var s = NewSetup();

        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);

        Assert.Equal([s.Wire], s.Selection.Current.Wires);
        Assert.Empty(s.Editor2.State.Selected); // not drawn on sheet 2
        Assert.Contains(s.Properties.Sections, p => p.Title == Dcad.Modules.Schematic.SchematicStrings.PropertiesWire);
    }

    [Fact]
    public void DeletingTheSelectedDevice_PrunesTheSelectionEverywhere()
    {
        var s = NewSetup();
        s.Tree.SelectDevice(s.E2);

        Assert.True(s.Store.Execute(new DeleteDevice(s.E2)).Succeeded);

        Assert.Empty(s.Selection.Current.Devices);
        Assert.True(s.Properties.IsEmpty);
        Assert.Empty(s.Grid.SelectedRows);
    }

    [Fact]
    public void RemovingASymbolOfTheSelectedDevice_KeepsTheDeviceSelectedInTheOtherViews()
    {
        var s = NewSetup();
        s.Tree.SelectDevice(s.E1);

        Assert.True(s.Store.Execute(new RemoveSymbol(s.Editor1.SheetId, s.E1SecondOnSheet1)).Succeeded);

        // Sheet 1's own prune is not a new pick: it must not replace the shared selection.
        Assert.Equal([s.E1], s.Selection.Current.Devices);
        Assert.Equal([EntityRef.Of(s.E1OnSheet2)], s.Editor2.State.Selected);
        Assert.Equal([EntityRef.Of(s.E1OnSheet1)], s.Editor1.State.Selected);
    }

    [Fact]
    public void TheProjectPanel_KeepsShowingTheSelectedDevice_AfterItsLabelChanges()
    {
        var s = NewSetup();
        s.Tree.SelectDevice(s.E1);

        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesDevice, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnDescription).Value = "Front left";

        Assert.Equal("Front left", s.Tree.SelectedDevice?.Description);
    }

    [Fact]
    public void Delete_RemovesSelectedLabelsAndTexts()
    {
        var s = NewSetup();
        var label = new SignalLabel { Id = SignalLabelId.New(), SignalName = "HEADLAMP", Position = new Point2(100, 50), AttachedWireId = s.Wire };
        var text = new TextNote { Id = TextNoteId.New(), Text = "Note", Position = new Point2(20, 20) };
        Assert.True(s.Store.Execute(new AddLabel(s.Editor1.SheetId, label)).Succeeded);
        Assert.True(s.Store.Execute(new AddText(s.Editor1.SheetId, text)).Succeeded);
        s.Editor1.State.ReplaceSelection([EntityRef.Of(label.Id), EntityRef.Of(text.Id)]);

        Assert.True(s.Editor1.DeleteSelection(withDevices: false));

        var sheet = s.Store.Current.Sheets[s.Editor1.SheetId];
        Assert.Empty(sheet.Labels);
        Assert.Empty(sheet.Texts);
        Assert.True(s.Store.Current.Wires.ContainsKey(s.Wire));
    }

    // M5-T8: properties

    [Fact]
    public void EditingADeviceField_IsOneUndoStep()
    {
        var s = NewSetup();
        s.Tree.SelectDevice(s.E1);
        var description = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesDevice, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnDescription);
        Assert.Equal("Left", description.Value);

        description.Value = "Front left";

        Assert.Equal("Front left", s.Store.Current.Devices[s.E1].Description);
        s.Store.Undo();
        Assert.Equal("Left", s.Store.Current.Devices[s.E1].Description);
        Assert.Equal("Left", description.Value);
    }

    [Fact]
    public void MultiSelect_ShowsMixedValues_AndEditsAllInOneUndoStep()
    {
        var s = NewSetup();
        s.Grid.SelectRows(s.Grid.Rows);
        var description = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesDevice, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnDescription);
        Assert.True(description.IsMixed);
        Assert.Equal(string.Empty, description.Value);
        Assert.True(s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesDevice, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnTag).IsReadOnly);

        description.Value = "Headlamp";

        Assert.All(s.Store.Current.Devices.Values, d => Assert.Equal("Headlamp", d.Description));
        Assert.False(description.IsMixed);
        s.Store.Undo();
        Assert.Equal(["Left", "Right"], s.Store.Current.Devices.Values.Select(d => d.Description).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void RenamingATag_RenamesTheDevice_AndARejectedTagRevertsWithAnError()
    {
        var s = NewSetup();
        s.Tree.SelectDevice(s.E1);
        var tag = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesDevice, Dcad.Modules.Schematic.SchematicStrings.DeviceColumnTag);

        tag.Value = "E2"; // taken
        Assert.NotNull(s.Properties.Error);
        Assert.Equal("E1", tag.Value);
        Assert.Equal("E1", s.Store.Current.Devices[s.E1].Tag);

        tag.Value = "E5";
        Assert.Null(s.Properties.Error);
        Assert.Equal("E5", s.Store.Current.Devices[s.E1].Tag);
    }

    [Fact]
    public void WireFields_EditTheWire_AndAnInvalidCsaChangesNothing()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);
        Assert.Equal("E1.X1.1", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesDeviceMore, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireFrom).Value);
        var csa = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireCsa);

        csa.Value = "abc";
        Assert.NotNull(s.Properties.Error);
        Assert.Equal(0.5, s.Store.Current.Wires[s.Wire].CsaMm2);
        Assert.Equal("0.5", csa.Value);

        csa.Value = "1.5";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireColor).Value = "rd";
        Assert.Equal(1.5, s.Store.Current.Wires[s.Wire].CsaMm2);
        Assert.Equal("RD", s.Store.Current.Wires[s.Wire].Color);

        // ...and they become the "last used" values new wires take.
        Assert.Equal((1.5, "RD"), (s.WireDefaults.LastCsaMm2, s.WireDefaults.LastColor));
    }

    [Fact]
    public void S9_TheWireColour_IsPickedFromThePalette_OfTheProjectsColours()
    {
        var s = NewSetup();
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Project.SetColor(new ColorDefinition("GN", 0x00A000))).Succeeded);
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);
        var colour = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireColor);

        Assert.True(colour.HasSwatches);
        colour.Swatches.Single(c => c.Value == "GN").Choose.Execute(null);

        Assert.Equal("GN", s.Store.Current.Wires[s.Wire].Color);
        Assert.NotNull(colour.ValueSwatch); // the button shows the colour picked
    }

    [Fact]
    public void SymbolFields_RotateMirrorAndMoveTheSelectedSymbols()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.E1OnSheet1), EntityRef.Of(s.E1SecondOnSheet1)]);

        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbolRotation).Value = "180";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbolMirrored).Value = Dcad.Sdk.Ui.PropertyField.True;
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, "X").Value = "120";

        var symbols = s.Store.Current.Sheets[s.Editor1.SheetId].Symbols;
        foreach (var id in new[] { s.E1OnSheet1, s.E1SecondOnSheet1 })
        {
            Assert.Equal(Rotation.R180, symbols[id].Rotation);
            Assert.True(symbols[id].Mirrored);
            Assert.Equal(120, symbols[id].Position.X);
        }

        Assert.Equal([50.0, 150.0], new[] { symbols[s.E1OnSheet1].Position.Y, symbols[s.E1SecondOnSheet1].Position.Y });
        s.Store.Undo(); // the X edit alone
        Assert.Equal(50, s.Store.Current.Sheets[s.Editor1.SheetId].Symbols[s.E1OnSheet1].Position.X);
    }

    [Fact]
    public void PickingASheet_ShowsTheSheet_AndItsTitleIsEditable()
    {
        var s = NewSetup();
        s.Pages.SelectedSheet = s.Pages.Sheets.Single(x => x.Id == s.Editor2.SheetId);
        var title = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSheet, Dcad.Modules.Schematic.SchematicStrings.PropertiesSheetTitle);

        title.Value = "Lamps";

        Assert.Equal("Lamps", s.Store.Current.Sheets[s.Editor2.SheetId].Title);
        Assert.Equal("2 Lamps", s.Editor2.Title);
        Assert.Null(s.Tree.SelectedDevice);
    }

    [Fact]
    public void NothingSelected_ShowsNoSections()
    {
        var s = NewSetup();

        Assert.True(s.Properties.IsEmpty);
        s.Tree.SelectedDevice = s.Tree.Groups.SelectMany(g => g.Devices).First();
        Assert.False(s.Properties.IsEmpty);
        s.Selection.Clear();
        Assert.True(s.Properties.IsEmpty);
    }

    [Fact]
    public void TextFields_EditTheTextNote_AndRotateSelectionTurnsIt()
    {
        var s = NewSetup();
        var textId = TextNoteId.New();
        s.Store.Execute(new AddText(s.Editor1.SheetId, new TextNote
        {
            Id = textId,
            Text = "Original Note",
            Position = new Point2(30, 40),
            HeightMm = 2.5,
        }));

        s.Editor1.State.ReplaceSelection([EntityRef.Of(textId)]);
        Assert.Equal("Original Note", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, Dcad.Modules.Schematic.SchematicStrings.PropertiesText).Value);
        Assert.Equal("2.5", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, Dcad.Modules.Schematic.SchematicStrings.PropertiesHeight).Value);
        Assert.Equal("0", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbolRotation).Value);

        // Edit properties
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, Dcad.Modules.Schematic.SchematicStrings.PropertiesText).Value = "Updated Note";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, Dcad.Modules.Schematic.SchematicStrings.PropertiesHeight).Value = "5.0";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, Dcad.Modules.Schematic.SchematicStrings.PropertiesAlign).Value = "Center";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, Dcad.Modules.Schematic.SchematicStrings.PropertiesBold).Value = Dcad.Sdk.Ui.PropertyField.True;
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, Dcad.Modules.Schematic.SchematicStrings.PropertiesFrame).Value = Dcad.Sdk.Ui.PropertyField.True;
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesText, "X").Value = "60";

        var note = s.Store.Current.Sheets[s.Editor1.SheetId].Texts[textId];
        Assert.Equal("Updated Note", note.Text);
        Assert.Equal(5.0, note.HeightMm);
        Assert.Equal(Dcad.Core.Library.HorizontalAlign.Center, note.HAlign);
        Assert.True(note.Bold);
        Assert.True(note.Framed);
        Assert.Equal(60, note.Position.X);

        // Rotate selection turns text counter-clockwise
        Assert.True(s.Editor1.RotateSelection());
        Assert.Equal(Rotation.R90, s.Store.Current.Sheets[s.Editor1.SheetId].Texts[textId].Rotation);

        // Undo
        s.Store.Undo();
        Assert.Equal(Rotation.R0, s.Store.Current.Sheets[s.Editor1.SheetId].Texts[textId].Rotation);
    }

    [Fact]
    public void LabelFields_EditTheSignalLabel_AndRotateSelectionTurnsIt()
    {
        var s = NewSetup();
        var labelId = SignalLabelId.New();
        s.Store.Execute(new AddLabel(s.Editor1.SheetId, new SignalLabel
        {
            Id = labelId,
            SignalName = "SIG_A",
            Position = new Point2(50, 50),
            HeightMm = 2.5,
            AttachedWireId = s.Wire,
        }));

        s.Editor1.State.ReplaceSelection([EntityRef.Of(labelId)]);
        Assert.Equal("SIG_A", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesLabel, Dcad.Modules.Schematic.SchematicStrings.PropertiesSignal).Value);
        Assert.Equal("1", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesLabel, Dcad.Modules.Schematic.SchematicStrings.PropertiesNet).Value);

        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesLabel, Dcad.Modules.Schematic.SchematicStrings.PropertiesSignal).Value = "SIG_B";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesLabel, Dcad.Modules.Schematic.SchematicStrings.PropertiesHeight).Value = "3.5";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesLabel, "Y").Value = "80";

        var label = s.Store.Current.Sheets[s.Editor1.SheetId].Labels[labelId];
        Assert.Equal("SIG_B", label.SignalName);
        Assert.Equal(3.5, label.HeightMm);
        Assert.Equal(80, label.Position.Y);

        Assert.True(s.Editor1.RotateSelection());
        Assert.Equal(Rotation.R90, s.Store.Current.Sheets[s.Editor1.SheetId].Labels[labelId].Rotation);
    }

    [Fact]
    public void GraphicFields_EditTheSheetGraphicProperties()
    {
        var s = NewSetup();
        var graphicId = SheetGraphicId.New();
        s.Store.Execute(new AddSheetGraphic(s.Editor1.SheetId, new SheetGraphic
        {
            Id = graphicId,
            Primitive = new Dcad.Core.Library.RectanglePrimitive(new Point2(10, 10), new Point2(30, 30)),
        }));

        s.Editor1.State.ReplaceSelection([EntityRef.Of(graphicId)]);
        Assert.Equal("Rectangle", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesGraphic, Dcad.Modules.Schematic.SchematicStrings.PropertiesShapeKind).Value);
        Assert.Equal("0.25", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesGraphic, Dcad.Modules.Schematic.SchematicStrings.PropertiesLineWidth).Value);
        Assert.Equal("Solid", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesGraphic, Dcad.Modules.Schematic.SchematicStrings.PropertiesDash).Value);

        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesGraphic, Dcad.Modules.Schematic.SchematicStrings.PropertiesLineWidth).Value = "0.70";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesGraphic, Dcad.Modules.Schematic.SchematicStrings.PropertiesDash).Value = "Dash";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesGraphic, Dcad.Modules.Schematic.SchematicStrings.PropertiesStroke).Value = "#FF0000";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesGraphic, Dcad.Modules.Schematic.SchematicStrings.PropertiesFill).Value = "#0000FF";

        var graphic = s.Store.Current.Sheets[s.Editor1.SheetId].Graphics[graphicId];
        Assert.Equal(0.70, graphic.Primitive.Style?.StrokeWidthMm);
        Assert.Equal(Dcad.Core.Library.DashStyle.Dash, graphic.Primitive.Style?.Dash);
        Assert.Equal(0xFF0000u, graphic.Primitive.Style?.Stroke);
        Assert.Equal(0x0000FFu, graphic.Primitive.Style?.Fill);
    }

    [Fact]
    public void SheetPropertiesFields_EditsTitleAndTitleBlockFields()
    {
        var s = NewSetup();
        s.Pages.SelectedSheet = s.Pages.Sheets.Single(x => x.Id == s.Editor1.SheetId);

        Assert.Equal(string.Empty, s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSheet, Dcad.Modules.Schematic.SchematicStrings.PropertiesSheetTitle).Value);
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSheet, Dcad.Modules.Schematic.SchematicStrings.PropertiesSheetTitle).Value = "Main Power Circuit";
        s.Field(FrameFieldNames.Of(FieldGroup.SignOff), FrameFieldNames.Of(FrameFields.Find(FrameFields.CreatedBy)!)).Value = "Engineer X";
        s.Field(FrameFieldNames.Of(FieldGroup.SignOff), FrameFieldNames.Of(FrameFields.Find(FrameFields.CheckedBy)!)).Value = "Lead Y";
        s.Field(FrameFieldNames.Of(FieldGroup.Document), FrameFieldNames.Of(FrameFields.Find(FrameFields.DateOfIssue)!)).Value = "2026-11-08";
        s.Field(FrameFieldNames.Of(FieldGroup.Document), FrameFieldNames.Of(FrameFields.Find(FrameFields.Revision)!)).Value = "B";

        var sheet = s.Store.Current.Sheets[s.Editor1.SheetId];
        Assert.Equal("Main Power Circuit", sheet.Title);
        Assert.Equal("Engineer X", sheet.TitleBlock["CreatedBy"]);
        Assert.Equal("Lead Y", sheet.TitleBlock["CheckedBy"]);
        Assert.Equal("2026-11-08", sheet.TitleBlock["DateOfIssue"]);
        Assert.Equal("B", sheet.TitleBlock["Revision"]);
    }

    /// <summary>CR-46: the page's rows are the fields of its plot frame; a project's value shows muted until the page has its own.</summary>
    [Fact]
    public void CR46_ThePagesRows_FollowItsPlotFrame_AndAProjectsValueCanBeComeBackTo()
    {
        var s = NewSetup();
        var id = s.Editor1.SheetId;
        var signOff = FrameFieldNames.Of(FieldGroup.SignOff);
        string Name(string key) => FrameFieldNames.Of(FrameFields.Find(key)!);
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Project.UpdateMeta(s.Store.Current.Meta with { Author = "An" })).Succeeded);
        s.Pages.SelectedSheet = s.Pages.Sheets.Single(x => x.Id == id);

        var drawn = s.Field(signOff, Name(FrameFields.CreatedBy));
        Assert.Equal((string.Empty, "An", false), (drawn.Value, drawn.Placeholder, drawn.CanGoBack));
        drawn.Value = "Binh";
        drawn.Beside!.Value = "2026-12-10";
        Assert.True(drawn.CanGoBack);
        Assert.Equal("2026-12-10", s.Store.Current.Sheets[id].TitleBlock[FrameFields.CreatedDate]);
        drawn.GoBackCommand.Execute(null);
        Assert.False(s.Store.Current.Sheets[id].TitleBlock.ContainsKey(FrameFields.CreatedBy));
        Assert.Null(s.Properties.Error);

        // A frame that prints a title and a field of its own: other rows, and the date signed is kept aside.
        var frame = s.Store.Current.PlotFrames[s.Store.Current.Sheets[id].PlotFrameId];
        var serial = new FrameField { Key = "Serial", Names = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("en", "Serial no. from")]), Owner = FieldOwner.ProjectThenPage };
        var block = new TitleBlock
        {
            Id = "acme/title",
            WidthMm = 60,
            HeightMm = 20,
            OwnFields = [serial],
            Elements = [new TextElement { Id = "title", X = 1, Y = 15, Text = "{Sheet.Title}", MaxWidthMm = 30 }, new TextElement { Id = "serial", X = 1, Y = 5, Text = serial.Expression }],
        };
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Project.SetPlotFrame(frame with { TitleBlocks = [new TitleBlockPlacement { Block = block }] })).Succeeded);

        Assert.DoesNotContain(s.Properties.Sections, x => x.Title == signOff);
        Assert.Equal(["Serial no. from"], s.Properties.Sections.Single(x => x.Title == FrameFieldNames.Of(FieldGroup.Own)).Fields.Select(f => f.Label));
        var kept = s.Properties.Sections.Single(x => x.Title.StartsWith(Dcad.Modules.Schematic.SchematicStrings.PageFieldsKept, StringComparison.Ordinal));
        Assert.Equal([Name(FrameFields.CreatedDate)], kept.Fields.Select(f => f.Label));
        Assert.False(kept.IsExpanded);

        var title = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSheet, Dcad.Modules.Schematic.SchematicStrings.PropertiesSheetTitle);
        title.Value = "Pump";
        Assert.Null(title.WarningText);
        title.Value = "Hydraulic power unit, main pump, solenoid valves and pressure switches";
        Assert.NotNull(title.WarningText);
    }

    [Fact]
    public void CR46_APagesNumberAndType_AreEditedInTheColumn_AndANumberInUseIsRefused()
    {
        var s = NewSetup();
        var id = s.Editor1.SheetId;
        s.Pages.SelectedSheet = s.Pages.Sheets.Single(x => x.Id == id);
        var page = Dcad.Modules.Schematic.SchematicStrings.PropertiesSheet;

        s.Field(page, Dcad.Modules.Schematic.SchematicStrings.PropertiesSheetNumber).Value = "2";
        Assert.NotNull(s.Properties.Error);
        Assert.Equal(1, s.Store.Current.Sheets[id].Number);
        s.Field(page, Dcad.Modules.Schematic.SchematicStrings.PropertiesSheetNumber).Value = "7";
        s.Field(page, Dcad.Modules.Schematic.SchematicStrings.PageTypeField).Value = FrameFieldNames.Of(SheetKind.Overview);
        Assert.Equal((7, SheetKind.Overview), (s.Store.Current.Sheets[id].Number, s.Store.Current.Sheets[id].Kind));
    }

    // CR-25: property editors told by the field (D-110), folding sections, the title block on screen

    [Fact]
    public void CR25_YesNoFields_AreCheckBoxes_IndeterminateWhileTheyDiffer()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.E1OnSheet1)]);
        var mirrored = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbolMirrored);
        Assert.True(mirrored.IsToggle);
        Assert.False(mirrored.IsChoice);
        Assert.False(mirrored.Checked);

        mirrored.Checked = true;
        Assert.True(s.Store.Current.Sheets[s.Editor1.SheetId].Symbols[s.E1OnSheet1].Mirrored);

        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.E1OnSheet1), EntityRef.Of(s.E1SecondOnSheet1)]);
        mirrored = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbolMirrored);
        Assert.Null(mirrored.Checked); // one is mirrored, one is not
        mirrored.Checked = true;
        Assert.All(new[] { s.E1OnSheet1, s.E1SecondOnSheet1 }, id => Assert.True(s.Store.Current.Sheets[s.Editor1.SheetId].Symbols[id].Mirrored));
    }

    [Fact]
    public void CR25_ThePlaceFields_ShowTheirUnit_AndTheSymbolSection_NoLongerRepeatsTheDevice()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.E1OnSheet1)]);

        Assert.Equal("mm", s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, "X").UnitText);
        var symbol = s.Properties.Sections.Single(x => x.Title.StartsWith(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, StringComparison.Ordinal));
        Assert.DoesNotContain(symbol.Fields, f => f.Label == Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbolDevice);
        Assert.Equal([Dcad.Modules.Schematic.SchematicStrings.DeviceChangePart, Dcad.Modules.Schematic.SchematicStrings.DeviceEditPart], s.Properties.Actions.Select(a => a.Label)); // E1 has a real part
    }

    [Fact]
    public void ASuggestionDropDown_WritingItsValueBackOnANewList_IsNoNewEdit_AndCannotLoop()
    {
        // The editable drop-down re-syncs its selection to a new item list and writes Value back; that once committed,
        // refreshed, gave a new list again - a stack overflow that closed the app on renaming a signal.
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);
        var signal = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireSignal);
        var writes = 0;
        signal.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PropertyFieldViewModel.SuggestionList) && writes++ < 50)
            {
                signal.Value = $"SIG_{writes}"; // as the drop-down does with the item it picks again
            }
        };

        signal.Value = "SIG_A";

        Assert.Equal("SIG_A", s.Store.Current.Wires[s.Wire].SignalName);
        Assert.True(writes <= 1, $"{writes} write-backs");
    }

    [Fact]
    public void CR25_TheWireSize_FollowsTheProjectsUnit_AndTheSignal_SuggestsTheProjectsNames()
    {
        var s = NewSetup();
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Project.UpdateSettings(s.Store.Current.Settings with { WireSizeDisplay = WireSizeDisplay.Awg })).Succeeded);
        var other = s.Store.Current.Wires[s.Wire] with { Id = WireId.New(), Number = "2", SignalName = "CAN_H" };
        Assert.True(s.Store.Execute(new AddWire(other)).Succeeded);
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);

        var csa = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireCsa);
        Assert.Equal(("20", "AWG"), (csa.Value, csa.UnitText));
        Assert.True(csa.IsSuggest);
        csa.Value = "18";
        Assert.Equal(WireSizes.AwgToMm2(18), s.Store.Current.Wires[s.Wire].CsaMm2, 6);

        var signal = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireSignal);
        Assert.True(signal.IsSuggest);
        Assert.Contains("CAN_H", signal.SuggestionList);
    }

    [Fact]
    public void CR25_AFoldedSection_StaysFolded_ForTheNextSelection()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);
        var wire = s.Properties.Sections.Single(x => x.Title.StartsWith(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, StringComparison.Ordinal));
        Assert.True(wire.IsExpanded);
        try
        {
            wire.IsExpanded = false;
            s.Editor1.State.ReplaceSelection([EntityRef.Of(s.E1OnSheet1)]);
            s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);
            Assert.False(s.Properties.Sections.Single(x => x.Title.StartsWith(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, StringComparison.Ordinal)).IsExpanded);
        }
        finally
        {
            s.Properties.Sections.Single(x => x.Title.StartsWith(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, StringComparison.Ordinal)).IsExpanded = true; // session-wide
        }
    }

    [Fact]
    public void CR25_APage_IsDrawnWithItsProject_SoTheTitleBlockShowsItsFields()
    {
        var s = NewSetup();
        Assert.Same(s.Store.Current, s.Editor1.Document);
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Project.UpdateMeta(s.Store.Current.Meta with { Name = "Truck" })).Succeeded);
        Assert.Equal("Truck", s.Editor1.Document!.Meta.Name);
    }

    // CR-28: colours picked from drop-downs, two-colour wires, hints, typed positions on 0.5 mm

    [Fact]
    public void CR28_TheWireColour_AndItsStripe_ArePickedFromTheColourTable_AndMakeATwoColourWire()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);
        var colour = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireColor);
        var stripe = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireStripe);
        Assert.True(colour.IsSwatchChoice && stripe.IsSwatchChoice);
        Assert.False(colour.IsText);
        Assert.Equal(string.Empty, stripe.Swatches[0].Value); // "(none)" first

        colour.SelectedSwatch = colour.Swatches.Single(c => c.Value == "YE");
        stripe.SelectedSwatch = stripe.Swatches.Single(c => c.Value == "GN");
        Assert.Equal("YE/GN", s.Store.Current.Wires[s.Wire].Color);

        colour.SelectedSwatch = colour.Swatches.Single(c => c.Value == "BU"); // the stripe stays
        Assert.Equal("BU/GN", s.Store.Current.Wires[s.Wire].Color);
        stripe.SelectedSwatch = stripe.Swatches[0];
        Assert.Equal("BU", s.Store.Current.Wires[s.Wire].Color);
    }

    [Fact]
    public void CR29_PickingAStripe_KeepsTheColourShown_InItsDropDown()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);
        var colour = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireColor);
        var stripe = s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesWire, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireStripe);
        colour.SelectedSwatch = colour.Swatches.Single(c => c.Value == "YE");
        var swatches = colour.Swatches;
        var told = new List<string?>();
        colour.PropertyChanged += (_, e) => told.Add(e.PropertyName);

        stripe.SelectedSwatch = stripe.Swatches.Single(c => c.Value == "PK");

        Assert.Equal("YE/PK", s.Store.Current.Wires[s.Wire].Color);
        // The same swatch list (a new one makes the drop-down drop its item), and the drop-down told to show it again.
        Assert.Same(swatches, colour.Swatches);
        Assert.Equal("YE", colour.SelectedSwatch?.Value);
        Assert.Contains(nameof(colour.SelectedSwatch), told);
    }

    [Fact]
    public void CR28_TheWireFields_SayWhatTheyAreFor()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.Wire)]);
        foreach (var label in new[] { Dcad.Modules.Schematic.SchematicStrings.PropertiesWireSignal, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireTwist,
            Dcad.Modules.Schematic.SchematicStrings.PropertiesWireType })
        {
            Assert.True(s.Properties.Sections.SelectMany(x => x.Fields).Single(f => f.Label == label).HasHint, label);
        }
    }

    [Fact]
    public void CR28_ATypedPosition_LandsOnHalfAMillimetre()
    {
        var s = NewSetup();
        s.Editor1.State.ReplaceSelection([EntityRef.Of(s.E1OnSheet1)]);

        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, "X").Value = "30.26";
        s.Field(Dcad.Modules.Schematic.SchematicStrings.PropertiesSymbol, "Y").Value = "71.74";

        var at = s.Store.Current.Sheets[s.Editor1.SheetId].Symbols[s.E1OnSheet1].Position;
        Assert.Equal((30.5, 71.5), (at.X, at.Y));
    }
}
